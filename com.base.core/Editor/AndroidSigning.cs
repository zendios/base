using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Base.Setup
{
    /// <summary>
    /// Remembers the two Android keystore passwords, so a build is signed without typing them after every Editor start
    /// (Unity keeps them in memory only). Base > Hub > Android Signing saves them once per game and computer. Windows
    /// encrypts them for the current user (DPAPI); the file is in the user's folder, never in the project. Windows only:
    /// on a Mac the passwords are typed in Player Settings, as before.
    /// </summary>
    [InitializeOnLoad]
    public static class AndroidSigning
    {
        public static bool Supported => Application.platform == RuntimePlatform.WindowsEditor;

        /// <summary>Two lines: the encrypted keystore password and the encrypted alias password.</summary>
        public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".android-signing", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) + ".txt");

        public static bool HasSaved => File.Exists(FilePath);

        /// <summary>Player Settings has both passwords, typed or loaded.</summary>
        public static bool Ready => !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass);

        // Not in a delayCall: a batch build (-executeMethod) starts before one runs
        static AndroidSigning() => Load();

        /// <summary>Fills Player Settings from the saved passwords; passwords typed there by hand stay. True when both are set.</summary>
        public static bool Load()
        {
            if (Ready || !Supported || !PlayerSettings.Android.useCustomKeystore || !HasSaved)
                return Ready;
            try
            {
                if (!Read(FilePath, out string store, out string key))
                    throw new InvalidDataException("the file is incomplete");
                PlayerSettings.Android.keystorePass = store;
                PlayerSettings.Android.keyaliasPass = key;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Base] The saved keystore passwords cannot be read ({e.Message}): save them again in Base > Hub > Android Signing.");
            }
            return Ready;
        }

        /// <summary>Checks both passwords against the game's keystore, then saves and uses them. Null = saved, else what is wrong.</summary>
        public static string Save(string storePassword, string keyPassword)
        {
            string error = Check(KeystorePath, PlayerSettings.Android.keyaliasName, storePassword, keyPassword);
            if (error != null)
                return error;
            Write(FilePath, storePassword, keyPassword);
            PlayerSettings.Android.keystorePass = storePassword;
            PlayerSettings.Android.keyaliasPass = keyPassword;
            return null;
        }

        /// <summary>Deletes the saved passwords and clears Player Settings.</summary>
        public static void Forget()
        {
            File.Delete(FilePath);
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
        }

        /// <summary>The keystore of Player Settings; one inside the project is stored as "{inproject}: Assets/x.keystore".</summary>
        public static string KeystorePath
        {
            get
            {
                const string inProject = "{inproject}:";
                string name = PlayerSettings.Android.keystoreName ?? "";
                return name.StartsWith(inProject) ? name.Substring(inProject.Length).Trim() : name;
            }
        }

        /// <summary>Null when both passwords open the alias. A certificate request needs both; its output is dropped.</summary>
        internal static string Check(string keystore, string alias, string storePassword, string keyPassword)
        {
            if (!File.Exists(keystore))
                return $"No keystore at \"{keystore}\".";
            if (string.IsNullOrEmpty(alias))
                return "Player Settings has no key alias.";
            if (string.IsNullOrEmpty(storePassword) || string.IsNullOrEmpty(keyPassword))
                return "Type the password.";
            string keytool = Keytool;
            if (!File.Exists(keytool))
                return $"No keytool at \"{keytool}\": install Android Build Support with OpenJDK in Unity Hub.";
            // in the environment of keytool, not on its command line, which other programs can read
            var info = new ProcessStartInfo(keytool, $"-certreq -keystore \"{keystore}\" -alias \"{alias}\" -storepass:env BASE_SIGN_STORE -keypass:env BASE_SIGN_KEY")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            info.EnvironmentVariables["BASE_SIGN_STORE"] = storePassword;
            info.EnvironmentVariables["BASE_SIGN_KEY"] = keyPassword;
            using (var process = Process.Start(info))
            {
                var errors = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd() + errors.Result;
                process.WaitForExit();
                if (process.ExitCode != 0)
                    return $"Wrong password, or the keystore has no alias \"{alias}\". Nothing was saved.";
                // PKCS12 has one password: keytool ignores another alias password (a warning naming -keypass), the build fails on it
                if (keyPassword != storePassword && output.Contains("-keypass"))
                    return "This keystore has one password for both: leave the alias password empty. Nothing was saved.";
                return null;
            }
        }

        internal static string Keytool => Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None), "OpenJDK/bin/keytool.exe");

        internal static void Write(string path, string storePassword, string keyPassword)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path, new[] { Protect(storePassword), Protect(keyPassword) });
        }

        internal static bool Read(string path, out string storePassword, out string keyPassword)
        {
            storePassword = keyPassword = null;
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2)
                return false;
            storePassword = Unprotect(lines[0]);
            keyPassword = Unprotect(lines[1]);
            return true;
        }

        // ---- Windows data protection (DPAPI): only the same Windows user can decrypt ----

        [StructLayout(LayoutKind.Sequential)]
        private struct Blob
        {
            public int size;
            public IntPtr data;
        }

        private const int NoPrompt = 1;   // CRYPTPROTECT_UI_FORBIDDEN

        [DllImport("crypt32.dll", SetLastError = true)]
        private static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);

        [DllImport("crypt32.dll", SetLastError = true)]
        private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        private static string Protect(string text) => Convert.ToBase64String(Crypt(System.Text.Encoding.UTF8.GetBytes(text), true));

        private static string Unprotect(string text) => System.Text.Encoding.UTF8.GetString(Crypt(Convert.FromBase64String(text), false));

        private static byte[] Crypt(byte[] bytes, bool protect)
        {
            GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            var output = new Blob();
            try
            {
                var input = new Blob { size = bytes.Length, data = pin.AddrOfPinnedObject() };
                bool done = protect
                    ? CryptProtectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoPrompt, ref output)
                    : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoPrompt, ref output);
                if (!done)
                    throw new InvalidOperationException("Windows error " + Marshal.GetLastWin32Error());
                var result = new byte[output.size];
                Marshal.Copy(output.data, result, 0, output.size);
                return result;
            }
            finally
            {
                pin.Free();
                if (output.data != IntPtr.Zero)
                    LocalFree(output.data);
            }
        }
    }
}
