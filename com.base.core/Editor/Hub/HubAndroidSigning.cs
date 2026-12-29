using System.IO;
using UnityEditor;
using UnityEngine;

namespace Base.Setup
{
    /// <summary>Android Signing: type the two keystore passwords once per computer; every later build is signed with them.</summary>
    internal class HubAndroidSigning : IHubTab
    {
        public string Title => "Android Signing";

        private string store = "", key = "";
        private string message;
        private MessageType messageType;

        public void OnEnable()
        {
            store = key = "";
            message = null;
        }

        public void OnGUI()
        {
            if (!AndroidSigning.Supported)
            {
                EditorGUILayout.HelpBox("Saving the passwords works on Windows only. Here, type them in Player Settings > Publishing Settings.", MessageType.Info);
                return;
            }
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(AndroidSigning.KeystorePath))
            {
                EditorGUILayout.HelpBox("The game has no keystore yet: choose or create one in Player Settings > Android > Publishing Settings (Custom Keystore).", MessageType.Warning);
                if (GUILayout.Button("Open Player Settings", BaseHub.ActionButton, GUILayout.ExpandWidth(false)))
                    SettingsService.OpenProjectSettings("Project/Player");
                return;
            }

            EditorGUILayout.LabelField("Type the two passwords once on this computer; Base then signs every build. Windows encrypts them for your " +
                "Windows user, outside the project (never in git). Keep your own copy of the passwords.", BaseHub.NoteWrapped);
            GUILayout.Space(4);
            EditorGUILayout.LabelField("Keystore", Path.GetFileName(AndroidSigning.KeystorePath));
            EditorGUILayout.LabelField("Alias", PlayerSettings.Android.keyaliasName);
            EditorGUILayout.LabelField("Status", AndroidSigning.HasSaved ? "Saved: builds are signed"
                : AndroidSigning.Ready ? "Typed in Player Settings: forgotten when Unity closes" : "No passwords: a build cannot be signed",
                AndroidSigning.HasSaved ? BaseHub.Good : BaseHub.Warn);
            GUILayout.Space(6);
            store = EditorGUILayout.PasswordField("Keystore password", store, GUILayout.MaxWidth(420));
            key = EditorGUILayout.PasswordField(new GUIContent("Alias password", "Leave it empty when it is the same as the keystore password"), key, GUILayout.MaxWidth(420));
            EditorGUILayout.LabelField(" ", "Leave the alias password empty when it is the same.", BaseHub.Note);

            EditorGUILayout.BeginHorizontal(BaseHub.ActionRow);
            using (new EditorGUI.DisabledScope(store.Length == 0))
                if (GUILayout.Button("Check and Save", BaseHub.ActionButton))
                {
                    string error = AndroidSigning.Save(store, key.Length > 0 ? key : store);
                    if (error == null)
                        OnEnable();
                    message = error ?? "Both passwords are correct and saved.";
                    messageType = error == null ? MessageType.Info : MessageType.Error;
                    GUI.FocusControl(null);
                }
            if (AndroidSigning.HasSaved && GUILayout.Button("Forget", BaseHub.ActionButton)
                && EditorUtility.DisplayDialog("Android Signing", "Delete the saved passwords from this computer? The keystore is not touched.", "Delete", "Cancel"))
            {
                AndroidSigning.Forget();
                OnEnable();
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            if (message != null)
                EditorGUILayout.HelpBox(message, messageType);
        }
    }
}
