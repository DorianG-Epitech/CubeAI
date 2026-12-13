using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// Réglages d'import des assets Quaternius (CC0) : rig Humanoid pour les personnages et la
/// bibliothèque d'animations, Generic pour les animaux, aucun rig pour le décor.
public class QImport : AssetPostprocessor
{
    static readonly string[] Loops = { "Idle", "Walk", "Run", "Jog", "Sit", "Sleep", "Lying", "Pray", "Kneel", "Lean", "Crouch", "Loop", "Eat", "Drink", "Work", "Dance", "Talk", "Sweep", "Chop", "Fish", "Hammer", "Swim", "Carry", "Gallop", "Fly" };

    void OnPreprocessModel()
    {
        if (!assetPath.Contains("/Resources/Q/")) return;
        var mi = (ModelImporter)assetImporter;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.importBlendShapes = false;
        mi.importCameras = false; mi.importLights = false;
        if (assetPath.Contains("/Chars/"))
        {
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
        }
        else if (assetPath.Contains("/Anim/"))
        {
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
        }
        else if (assetPath.Contains("/UACP/"))
        {
            // Ultimate Animated Character Pack : rig Generic + animations embarquées (Idle, Walk, Run, Sword, Death...)
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
        }
        else if (assetPath.Contains("/Animals/"))
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
        }
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.Contains("/Resources/Q/")) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;
        foreach (var c in clips)
        {
            bool loop = assetPath.Contains("/UACP/") ? (c.name.Contains("Idle") || c.name.Contains("Walk") || c.name.Contains("Run") || c.name.Contains("Dance")) : assetPath.Contains("/Animals/") ? !(c.name.Contains("Death") || c.name.Contains("Attack") || c.name.Contains("Jump") || c.name.Contains("Hit")) : Loops.Any(l => c.name.Contains(l)) && !c.name.Contains("Enter") && !c.name.Contains("Exit") && !c.name.Contains("_Start") && !c.name.Contains("_End");
            c.loopTime = loop;
            c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Resources/Q/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Compressed;
    }

    /// Inventaire : tailles des modèles, clips d'animation (pour caler les postures et le village).
    public static void Reimport()
    {
        AssetDatabase.ImportAsset("Assets/CubeAI/Resources/Q", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        MakeControllers();
        Inspect();
    }

    /// Contrôleurs d'animation générés : un état par clip (nom sans « Rig| »), passe IK activée
    /// (regard, mains vers la bouche, mains jointes pour prier...).
    public static void MakeControllers()
    {
        Directory.CreateDirectory("Assets/CubeAI/Resources/Q/Ctrl");
        Make("Assets/CubeAI/Resources/Q/Anim/UAL.fbx", "Assets/CubeAI/Resources/Q/Ctrl/Humanoid.controller", "Idle_Loop", true);
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/CubeAI/Resources/Q/Animals" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            Make(p, "Assets/CubeAI/Resources/Q/Ctrl/" + Path.GetFileNameWithoutExtension(p) + ".controller", "Idle", false);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[CubeAI] contrôleurs générés");
    }
    static void Make(string fbx, string outPath, string def, bool ik)
    {
        AssetDatabase.DeleteAsset(outPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(outPath);
        var layer = ctrl.layers[0];
        layer.iKPass = ik;
        var layers = ctrl.layers; layers[0] = layer; ctrl.layers = layers;
        var sm = ctrl.layers[0].stateMachine;
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")))
        {
            var n = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
            var st = sm.AddState(n);
            st.motion = clip;
            st.iKOnFeet = false;
            if (n == def) sm.defaultState = st;
        }
    }
    public static void Inspect()
    {
        var sb = new StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/CubeAI/Resources/Q" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (!go) continue;
            var inst = (GameObject)Object.Instantiate(go);
            var rs = inst.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds();
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var mats = rs.SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name + (m.mainTexture ? "[" + m.mainTexture.name + "]" : "")).Distinct();
            sb.AppendLine($"{p.Replace("Assets/CubeAI/Resources/", "")} size={b.size.x:0.00}x{b.size.y:0.00}x{b.size.z:0.00} center={b.center.x:0.00},{b.center.y:0.00},{b.center.z:0.00} mats={string.Join(",", mats)}");
            Object.DestroyImmediate(inst);
            if (p.Contains("/Anim/") || p.Contains("/Animals/") || p.Contains("/Chars/"))
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).Select(c => $"{c.name}({c.length:0.0}s{(c.isLooping ? ",loop" : "")})");
                sb.AppendLine("   clips: " + string.Join(" ", clips));
                var av = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Avatar>().FirstOrDefault();
                if (av) sb.AppendLine($"   avatar: valid={av.isValid} human={av.isHuman}");
            }
        }
        File.WriteAllText("/workspace/cubeai/inspect.txt", sb.ToString());
        Debug.Log("[CubeAI] inspect ok");
    }
}
