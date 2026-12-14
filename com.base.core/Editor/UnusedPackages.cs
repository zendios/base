using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Base.Setup
{
    /// <summary>
    /// Setup > Unused packages: the manifest's packages (built-in modules included) that the game does not use, to
    /// remove them. A package is "in use" when one of these says so:
    ///  1. code: a compiled assembly of the game or of another package references its assembly (the compiler only
    ///     records the assemblies a DLL really uses; every built-in module is its own UnityEngine.*Module assembly),
    ///     or the game's code names that assembly in a string (reflection). A reference an asmdef makes only through
    ///     a versionDefine on the package is optional: listed unused, not ticked;
    ///  2. settings: Unity Analytics switched on in Project Settings;
    ///  3. scenes / prefabs / assets / Project Settings: a built-in component of the module is serialized there (its
    ///     class ID, e.g. NavMeshAgent, WheelCollider), baked occlusion, a video file, or any asset of the package is
    ///     referenced (its GUID: script, prefab, shader, material...);
    ///  4. dependencies: a package that stays needs it (a package needed only by packages removed too is unused).
    /// Base's own needs and the SDKs are never listed. Remove backs manifest.json up first (Restore puts it back).
    /// </summary>
    internal class UnusedPackages
    {
        private const string ManifestPath = "Packages/manifest.json";
        private const string BackupPath = "Packages/manifest.json.bak";
        private const string ConnectSettingsPath = "ProjectSettings/UnityConnectSettings.asset";
        private const string ModulePrefix = "com.unity.modules.";

        /// <summary>Never offered: what Base Core needs.</summary>
        private static readonly string[] Protected =
        {
            "com.unity.textmeshpro", "com.unity.ugui", "com.unity.inputsystem", "com.unity.2d.sprite",
            "com.unity.modules.androidjni", "com.unity.modules.animation", "com.unity.modules.audio",
            "com.unity.modules.imageconversion", "com.unity.modules.imgui", "com.unity.modules.jsonserialize",
            "com.unity.modules.particlesystem", "com.unity.modules.ui", "com.unity.modules.uielements",
            "com.unity.modules.unitywebrequest", "com.unity.modules.unitywebrequestassetbundle", "com.unity.modules.unitywebrequestaudio",
            "com.unity.modules.unitywebrequesttexture", "com.unity.modules.unitywebrequestwww", "com.unity.modules.assetbundle",
        };

        /// <summary>
        /// Editor tools: the developer uses them (code editor, device log, profiling, tests, the unity CLI), no scene or
        /// asset does, so the scan would always call them unused. Never offered.
        /// </summary>
        private static readonly string[] EditorToolPrefixes =
        {
            "com.unity.ide.", "com.unity.mobile.android-logcat", "com.unity.test-framework", "com.unity.testtools.",
            "com.unity.pipeline", "com.unity.collab-proxy", "com.unity.memoryprofiler", "com.unity.performance.profile-analyzer",
            "com.unity.project-auditor", "com.unity.device-simulator", "com.unity.editorcoroutines", "com.unity.ai.assistant",
        };

        private static bool IsEditorTool(string id) => EditorToolPrefixes.Any(id.StartsWith);

        /// <summary>Built-in components of a module (serialized class IDs).</summary>
        private static readonly Dictionary<string, (int id, string name)[]> ModuleClasses = new Dictionary<string, (int, string)[]>
        {
            ["ai"] = new[] { (195, "NavMeshAgent"), (208, "NavMeshObstacle"), (191, "OffMeshLink"), (238, "NavMeshData") },
            ["cloth"] = new[] { (183, "Cloth") },
            ["director"] = new[] { (320, "PlayableDirector") },
            ["physics"] = new[] { (54, "Rigidbody"), (65, "BoxCollider"), (135, "SphereCollider"), (136, "CapsuleCollider"), (64, "MeshCollider"),
                (143, "CharacterController"), (59, "HingeJoint"), (138, "FixedJoint"), (145, "SpringJoint"), (144, "CharacterJoint"),
                (153, "ConfigurableJoint"), (75, "ConstantForce"), (134, "PhysicMaterial"), (171, "ArticulationBody") },
            ["physics2d"] = new[] { (50, "Rigidbody2D"), (58, "CircleCollider2D"), (60, "PolygonCollider2D"), (61, "BoxCollider2D"), (68, "EdgeCollider2D"),
                (70, "CapsuleCollider2D"), (66, "CompositeCollider2D"), (62, "PhysicsMaterial2D") },
            ["terrain"] = new[] { (218, "Terrain"), (156, "TerrainData") },
            ["terrainphysics"] = new[] { (154, "TerrainCollider") },
            ["tetgen"] = new[] { (220, "LightProbeGroup") },
            ["tilemap"] = new[] { (1839735485, "Tilemap"), (483693784, "TilemapRenderer"), (19719996, "TilemapCollider2D") },
            ["umbra"] = new[] { (192, "OcclusionArea"), (41, "OcclusionPortal"), (363, "OcclusionCullingData") },
            ["vehicles"] = new[] { (146, "WheelCollider") },
            ["video"] = new[] { (328, "VideoPlayer"), (329, "VideoClip") },
            ["wind"] = new[] { (182, "WindZone") },
        };

        private static readonly string[] VideoExtensions = { ".mp4", ".mov", ".webm", ".m4v", ".avi", ".ogv", ".vp8" };

        /// <summary>Serialized asset files read for class IDs and GUID references.</summary>
        private static readonly string[] YamlExtensions =
        {
            ".unity", ".prefab", ".asset", ".playable", ".controller", ".overridecontroller", ".mat", ".anim", ".mask",
            ".spriteatlas", ".spriteatlasv2", ".signal", ".lighting", ".preset", ".terrainlayer",
        };

        internal class Row
        {
            public string id;
            public string usedBy;     // null = unused
            public string note;       // on an unused row: what to know before removing it
            public bool selected;
        }

        public List<Row> Rows { get; private set; }
        private readonly List<string> limits = new List<string>();
        private AddAndRemoveRequest request;

        public static bool HasBackup => File.Exists(BackupPath);

        /// <summary>Checks every candidate (code, settings, assets, dependencies).</summary>
        public void Scan(Dictionary<string, PackageInfo> installed)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Unused packages", "Reading the compiled assemblies...", 0.1f);
                var code = CodeReferences(installed);
                EditorUtility.DisplayProgressBar("Unused packages", "Reading scenes, prefabs, assets and scripts...", 0.4f);
                var assets = ScanAssets(installed);
                EditorUtility.DisplayProgressBar("Unused packages", "Checking dependencies...", 0.9f);

                var sdks = new HashSet<string>(BaseSdks.All.Select(s => s.id));
                Rows = ManifestPackages()
                    .Where(id => !Protected.Contains(id) && !IsEditorTool(id) && !sdks.Contains(id) && !id.StartsWith("com.base.") && !id.StartsWith("com.google.") && !id.StartsWith("appsflyer"))
                    .OrderBy(id => id.StartsWith(ModulePrefix) ? 1 : 0).ThenBy(id => id)
                    .Select(id => new Row { id = id, usedBy = UsedBy(id, installed, code, assets, out string optional), note = optional })
                    .ToList();
                ResolveDependencies(Rows, installed.Values.ToDictionary(p => p.name, p => p.dependencies.Select(d => d.name).ToArray()));
                foreach (var r in Rows)
                    r.selected = r.usedBy == null && r.note?.StartsWith("optional", StringComparison.Ordinal) != true;

                limits.Clear();
                if (assets.binary.Count > 0)
                    limits.Add($"{assets.binary.Count} binary asset(s) not read (only text-serialized files are): " + Names(assets.binary));
                if (code.wholeEngine.Count > 0)
                    limits.Add($"{code.wholeEngine.Count} plugin DLL(s) link UnityEngine.dll as a whole, so the modules they use are not known: " + Names(code.wholeEngine));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        public void Draw(Dictionary<string, PackageInfo> installed, Action changed)
        {
            BaseHub.Header("Unused packages", "Packages (built-in modules included) the game does not use: not referenced by any compiled code, " +
                                             "not in any scene / prefab / asset, not needed by another package that stays. Code only under " +
                                             "#if !UNITY_EDITOR is not seen. Check the list before removing.");
            EditorGUILayout.BeginHorizontal(BaseHub.ActionRow);
            using (new EditorGUI.DisabledScope(request != null))
            {
                if (GUILayout.Button(new GUIContent(Rows == null ? "Find unused packages" : "Find again", "Lists packages nothing in the project uses"), BaseHub.ActionButton))
                    Scan(installed);
                using (new EditorGUI.DisabledScope(Rows == null || !Rows.Any(r => r.selected)))
                    if (GUILayout.Button("Remove selected", BaseHub.ActionButton))
                        Remove(changed);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!HasBackup))
                    if (GUILayout.Button(new GUIContent("Restore", "Put back Packages/manifest.json from before the last Remove"), BaseHub.ActionButton))
                        Restore(changed);
            }
            EditorGUILayout.EndHorizontal();
            if (request != null)
            {
                EditorGUILayout.HelpBox("Removing...", MessageType.Info);
                if (request.IsCompleted)
                {
                    if (request.Status == StatusCode.Failure)
                        Debug.LogError("[Base Setup] remove failed: " + request.Error?.message);
                    request = null;
                    Rows = null;
                    changed();
                }
            }
            if (Rows == null)
                return;
            foreach (var limit in limits)
                EditorGUILayout.HelpBox(limit, MessageType.Warning);
            if (Rows.Count == 0)
            {
                EditorGUILayout.HelpBox("Nothing to remove.", MessageType.Info);
                return;
            }
            foreach (var r in Rows)
            {
                EditorGUILayout.BeginHorizontal();
                using (new EditorGUI.DisabledScope(r.usedBy != null))
                    r.selected = EditorGUILayout.Toggle(r.selected && r.usedBy == null, GUILayout.Width(18));
                EditorGUILayout.LabelField(r.id.Replace(ModulePrefix, "module: "), BaseHub.Body, GUILayout.Width(260));
                string status = r.usedBy != null ? "In use: " + r.usedBy : r.note != null ? "Unused: " + r.note : "Unused";
                EditorGUILayout.LabelField(new GUIContent(status, status), r.usedBy == null ? BaseHub.Good : BaseHub.Muted);
                EditorGUILayout.EndHorizontal();
            }
        }

        private void Remove(Action changed)
        {
            var ids = Rows.Where(r => r.selected && r.usedBy == null).Select(r => r.id).ToArray();
            if (!EditorUtility.DisplayDialog("Unused packages", "Remove from Packages/manifest.json (backup: manifest.json.bak, Restore puts it back):\n\n" + string.Join("\n", ids), "Remove", "Cancel"))
                return;
            File.Copy(ManifestPath, BackupPath, true);
            Debug.Log($"[Base Setup] removing {string.Join(", ", ids)} (backup {BackupPath})");
            request = Client.AddAndRemove(null, ids);
        }

        private void Restore(Action changed)
        {
            if (!EditorUtility.DisplayDialog("Unused packages", "Put back Packages/manifest.json from manifest.json.bak?", "Restore", "Cancel"))
                return;
            File.Copy(BackupPath, ManifestPath, true);
            File.Delete(BackupPath);
            Debug.Log("[Base Setup] manifest.json restored from the backup");
            Rows = null;
            Client.Resolve();
            changed();
        }

        // ---- checks ----

        /// <summary>
        /// Why the package is used by code, settings or assets, or null. <paramref name="optional"/> tells which
        /// assembly would use it if present (an asmdef versionDefine) when nothing else does.
        /// </summary>
        private static string UsedBy(string id, Dictionary<string, PackageInfo> installed, Code code, Assets assets, out string optional)
        {
            optional = null;
            var assemblies = AssemblyNames(id, installed);

            // 1. code: compiled references, then names in strings (Type.GetType, Assembly.Load)
            foreach (var asm in assemblies)
                if (code.users.TryGetValue(asm, out var users))
                {
                    string hard = users.FirstOrDefault(u => !IsOptionalFor(u, id));
                    if (hard != null)
                        return $"{asm} used by {hard}";
                    optional = optional ?? $"optional for {users[0]} (it compiles without it)";
                }
            foreach (var asm in assemblies)
                if (assets.strings.TryGetValue(asm, out var file))
                    return $"{asm} named in {file} (reflection)";

            // 2. settings
            if (id == ModulePrefix + "unityanalytics" && File.Exists(ConnectSettingsPath) && AnalyticsOn(File.ReadAllText(ConnectSettingsPath)))
                return "Unity Analytics is on (Project Settings > Services)";

            // 3. assets
            if (id.StartsWith(ModulePrefix))
            {
                string module = id.Substring(ModulePrefix.Length);
                if (ModuleClasses.TryGetValue(module, out var classes))
                    foreach (var (cid, name) in classes)
                        if (assets.classIds.TryGetValue(cid, out var file))
                            return $"{name} in {file}";
                if (assets.modules.TryGetValue(module, out var why))
                    return why;
            }
            else if (installed.TryGetValue(id, out var info) && !string.IsNullOrEmpty(info.resolvedPath))
            {
                foreach (var meta in Directory.EnumerateFiles(info.resolvedPath, "*.meta", SearchOption.AllDirectories))
                {
                    var m = Regex.Match(File.ReadAllText(meta), @"guid: ([0-9a-f]{32})");
                    if (m.Success && assets.guids.TryGetValue(m.Groups[1].Value, out var file) && !IsInside(file, info.resolvedPath))
                        return $"{Path.GetFileName(meta.Substring(0, meta.Length - 5))} in {Path.GetFileName(file)}";
                }
            }
            return null;
        }

        /// <summary>
        /// A row nothing uses directly stays unused unless a package that stays needs it. A needer that is itself
        /// unused does not count (removing both is fine); every other installed package stays.
        /// </summary>
        internal static void ResolveDependencies(List<Row> rows, Dictionary<string, string[]> dependencies)
        {
            var unused = new HashSet<string>(rows.Where(r => r.usedBy == null).Select(r => r.id));
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var row in rows.Where(r => unused.Contains(r.id)).ToList())
                {
                    string needer = dependencies.Where(d => d.Key != row.id && !unused.Contains(d.Key) && d.Value.Contains(row.id))
                        .Select(d => d.Key).OrderBy(x => x).FirstOrDefault();
                    if (needer == null)
                        continue;
                    row.usedBy = "needed by " + needer;
                    row.note = null;
                    unused.Remove(row.id);
                    changed = true;
                }
            }
            foreach (var row in rows.Where(r => unused.Contains(r.id) && r.note == null))
            {
                var needers = dependencies.Where(d => d.Key != row.id && d.Value.Contains(row.id)).Select(d => d.Key).OrderBy(x => x).ToList();
                if (needers.Count > 0)
                    row.note = $"needed only by {string.Join(", ", needers)}, removed too";
            }
        }

        /// <summary>The asmdef text references the package only through a versionDefine (code under #if).</summary>
        internal static bool OptionalIn(string asmdef, string packageId)
        {
            int start = asmdef.IndexOf("\"versionDefines\"", StringComparison.Ordinal);
            return start >= 0 && Regex.IsMatch(asmdef.Substring(start), "\"name\"\\s*:\\s*\"" + Regex.Escape(packageId) + "\"");
        }

        /// <summary>UnityConnectSettings.asset has the legacy Unity Analytics switched on.</summary>
        internal static bool AnalyticsOn(string connectSettings) =>
            Regex.IsMatch(connectSettings, @"UnityAnalyticsSettings:\s*\r?\n\s*m_Enabled: 1");

        /// <summary>A scene that points at baked occlusion data (the Umbra module reads it at runtime).</summary>
        internal static bool HasBakedOcclusion(string scene) =>
            Regex.IsMatch(scene, @"m_OcclusionCullingData: \{fileID: [1-9]");

        /// <summary>The comma-separated parts of every string literal in C# source ("Type, Assembly" included).</summary>
        internal static IEnumerable<string> StringParts(string source) =>
            Regex.Matches(source, "\"([^\"\\\\\\r\\n]{3,300})\"").Cast<Match>()
                .SelectMany(m => m.Groups[1].Value.Split(','))
                .Select(x => x.Trim()).Where(x => x.Length > 2);

        private static readonly Dictionary<string, string> AsmdefTexts = new Dictionary<string, string>();

        private static bool IsOptionalFor(string assembly, string packageId)
        {
            if (!AsmdefTexts.TryGetValue(assembly, out var text))
            {
                string path = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assembly);
                try { text = path == null ? "" : File.ReadAllText(Path.GetFullPath(path)); }
                catch (IOException) { text = ""; }
                AsmdefTexts[assembly] = text;
            }
            return OptionalIn(text, packageId);
        }

        private static bool IsInside(string file, string folder) =>
            Path.GetFullPath(file).StartsWith(Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static string Names(List<string> names) => string.Join(", ", names.Take(5)) + (names.Count > 5 ? "..." : "");

        /// <summary>
        /// The assemblies a package brings: UnityEngine.XModule / UnityEditor.XModule for a built-in module, its asmdef
        /// names otherwise.
        /// </summary>
        private static List<string> AssemblyNames(string id, Dictionary<string, PackageInfo> installed)
        {
            if (id.StartsWith(ModulePrefix))
            {
                string match = id.Substring(ModulePrefix.Length).Replace(".", "") + "module";
                return AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetName().Name)
                    .Where(n => (n.StartsWith("UnityEngine.") || n.StartsWith("UnityEditor.")) && n.Substring(n.IndexOf('.') + 1).ToLowerInvariant() == match)
                    .Distinct().ToList();
            }
            if (!installed.TryGetValue(id, out var info) || string.IsNullOrEmpty(info.resolvedPath))
                return new List<string>();
            return Directory.EnumerateFiles(info.resolvedPath, "*.asmdef", SearchOption.AllDirectories)
                .Select(f => Regex.Match(File.ReadAllText(f), "\"name\"\\s*:\\s*\"([^\"]+)\""))
                .Where(m => m.Success).Select(m => m.Groups[1].Value)
                .Concat(Directory.EnumerateFiles(info.resolvedPath, "*.dll", SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension))
                .ToList();
        }

        private class Code
        {
            public readonly Dictionary<string, List<string>> users = new Dictionary<string, List<string>>();   // referenced assembly -> project assemblies using it
            public readonly List<string> wholeEngine = new List<string>();                                      // DLLs linking UnityEngine.dll, not its modules
        }

        /// <summary>Which project assemblies (game or package) reference which assemblies.</summary>
        private static Code CodeReferences(Dictionary<string, PackageInfo> installed)
        {
            string project = Path.GetFullPath(".").Replace('\\', '/');
            var owners = CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                .ToDictionary(a => a.name, a => Owner(a.sourceFiles.FirstOrDefault() ?? ""));
            var result = new Code();
            AsmdefTexts.Clear();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string location;
                try { location = asm.IsDynamic ? "" : asm.Location.Replace('\\', '/'); }
                catch (NotSupportedException) { continue; }
                if (!location.StartsWith(project))
                    continue;   // Unity / .NET itself
                string name = asm.GetName().Name;
                string owner = owners.TryGetValue(name, out var o) ? o : Owner(location.Substring(project.Length + 1));
                foreach (var r in asm.GetReferencedAssemblies())
                {
                    if (r.Name == "UnityEngine" && !owners.ContainsKey(name))
                        result.wholeEngine.Add(name);
                    // a package's own assemblies referencing each other do not count as a use of that package
                    if (owners.TryGetValue(r.Name, out var refOwner) && refOwner == owner)
                        continue;
                    if (!result.users.TryGetValue(r.Name, out var list))
                        result.users[r.Name] = list = new List<string>();
                    list.Add(name);
                }
            }
            return result;
        }

        /// <summary>The package a project path belongs to ("game" for Assets/).</summary>
        private static string Owner(string path)
        {
            path = path.Replace('\\', '/');
            if (path.StartsWith("Assets/"))
                return "game";
            var m = Regex.Match(path, @"(?:Packages|Library/PackageCache)/([^/@]+)");
            return m.Success ? m.Groups[1].Value : "game";
        }

        private class Assets
        {
            public readonly Dictionary<int, string> classIds = new Dictionary<int, string>();
            public readonly Dictionary<string, string> guids = new Dictionary<string, string>();     // referenced GUID -> first file (path)
            public readonly Dictionary<string, string> modules = new Dictionary<string, string>();   // module -> other evidence (video, occlusion)
            public readonly Dictionary<string, string> strings = new Dictionary<string, string>();   // string literal part in game code -> first script
            public readonly List<string> binary = new List<string>();
        }

        /// <summary>
        /// Class IDs and GUID references serialized in the game's scenes / prefabs / assets (Assets/, Project Settings,
        /// the Base packages and embedded / local packages, whose prefabs the game uses), and the string literals of the
        /// game's scripts (Assets/, embedded / local packages).
        /// </summary>
        private static Assets ScanAssets(Dictionary<string, PackageInfo> installed)
        {
            var result = new Assets();
            var roots = new List<(string path, bool gameCode)> { ("Assets", true), ("ProjectSettings", false) };
            roots.AddRange(installed.Values
                .Where(p => p.name.StartsWith("com.base.") || p.source == PackageSource.Embedded || p.source == PackageSource.Local)
                .Where(p => Directory.Exists(p.resolvedPath))
                .Select(p => (p.resolvedPath, !p.name.StartsWith("com.base."))));
            var header = new Regex(@"^--- !u!(\d+) &", RegexOptions.Multiline);
            var guid = new Regex(@"guid: ([0-9a-f]{32})");
            foreach (var (root, gameCode) in roots.Distinct())
                foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    string name = Path.GetFileName(file);
                    if (VideoExtensions.Contains(ext))
                    {
                        if (!result.modules.ContainsKey("video")) result.modules["video"] = "video file " + name;
                        continue;
                    }
                    if (ext == ".cs" && gameCode)
                    {
                        foreach (var part in StringParts(File.ReadAllText(file)))
                            if (!result.strings.ContainsKey(part)) result.strings[part] = name;
                        continue;
                    }
                    if (!YamlExtensions.Contains(ext))
                        continue;
                    string text;
                    try { text = File.ReadAllText(file); }
                    catch (IOException) { continue; }
                    if (!text.StartsWith("%YAML"))
                    {
                        if (root != "ProjectSettings") result.binary.Add(name);
                        continue;   // binary serialization: not readable here
                    }
                    foreach (Match m in header.Matches(text))
                    {
                        int id = int.Parse(m.Groups[1].Value);
                        if (!result.classIds.ContainsKey(id)) result.classIds[id] = name;
                    }
                    foreach (Match m in guid.Matches(text))
                        if (!result.guids.ContainsKey(m.Groups[1].Value)) result.guids[m.Groups[1].Value] = file;
                    if (ext == ".unity" && !result.modules.ContainsKey("umbra") && HasBakedOcclusion(text))
                        result.modules["umbra"] = "baked occlusion in " + name;
                }
            return result;
        }

        /// <summary>The direct dependencies of Packages/manifest.json.</summary>
        private static IEnumerable<string> ManifestPackages()
        {
            string json = File.ReadAllText(ManifestPath);
            int start = json.IndexOf("\"dependencies\"", StringComparison.Ordinal);
            if (start < 0) return Enumerable.Empty<string>();
            int open = json.IndexOf('{', start), close = json.IndexOf('}', open);
            return Regex.Matches(json.Substring(open, close - open), "\"([^\"]+)\"\\s*:").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        }
    }
}
