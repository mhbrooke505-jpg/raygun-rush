// Raygun Rush: one-click import setup for the rigged characters.
// Put this file in any folder named "Editor" in your Unity project.
// Select one or more character .fbx files (each with its <name>_clips.json next to it), then
// run  Tools > Raygun Rush > Set Up Selected Characters.
//
// For each character it:
//   * imports the model as Humanoid (Optimize Game Objects off, so the weapon sockets stay)
//   * names the clips, sets Loop Time, makes all clips in place (root baked into pose),
//     adds the gameplay Animation Events, and splits Jump into Start / Air / Land
//   * creates <name>_UpperBody.mask: arms and head only, without Body, so the hips and
//     spine keep moving with the run underneath
//   * builds <name>_Animator.controller:
//       Base layer      Locomotion (Idle -> Run blend on Speed) + Jump Start/Air/Land
//       UpperBody layer weapon hold/aim chosen by the Weapon int, Fire trigger,
//                       and a trigger per attack clip (Melee, SpearMelee, KunaiThrow...)
//       Attacks triggered while standing (Speed < 0.1) also play on the base layer,
//       so they are full body. While running, only the arms and head play them.
// Running it again rebuilds the controller and masks from scratch.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class RaygunRushAnimSetup
{
    [Serializable] class EventInfo { public int frame; public string function; }
    [Serializable] class SplitInfo { public string name; public int start; public int end; public bool loop; }
    [Serializable] class ClipInfo { public string name; public int frames; public bool loop; public string layer; public EventInfo[] events; public SplitInfo[] splits; }
    [Serializable] class Manifest { public string character; public int fps; public float run_speed_mps; public string main_weapon; public ClipInfo[] clips; }

    [MenuItem("Tools/Raygun Rush/Set Up Selected Characters")]
    static void SetUpSelected()
    {
        var paths = Selection.objects.Select(AssetDatabase.GetAssetPath)
            .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToList();
        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog("Raygun Rush", "Select one or more character .fbx files first.", "OK");
            return;
        }
        foreach (var p in paths)
        {
            try { SetUp(p); }
            catch (Exception e) { Debug.LogError($"Raygun Rush setup failed for {p}: {e}"); }
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Raygun Rush/Set Up Selected Characters", true)]
    static bool Validate() => Selection.objects.Any(o => AssetDatabase.GetAssetPath(o).EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));

    public static void SetUp(string fbxPath)
    {
        string dir = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
        string name = Path.GetFileNameWithoutExtension(fbxPath);
        string jsonPath = $"{dir}/{name}_clips.json";
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
        if (json == null) throw new FileNotFoundException($"{jsonPath} not found next to the fbx");
        var man = JsonUtility.FromJson<Manifest>(json.text);

        // ---- 1. rig ------------------------------------------------------------------
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.optimizeGameObjects = false;
        imp.importAnimation = true;
        imp.resampleCurves = true;
        imp.animationCompression = ModelImporterAnimationCompression.Optimal;
        imp.animationRotationError = 0.1f;   // keep the small breathing / sway motion
        imp.animationPositionError = 0.1f;
        imp.animationScaleError = 0.25f;
        imp.SaveAndReimport();

        // mask used by every clip so that non-humanoid bones (sleeves, fringe) keep their curves
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        var fullMask = new AvatarMask();
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            fullMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, true);
        fullMask.AddTransformPath(model.transform, true);
        for (int i = 0; i < fullMask.transformCount; i++) fullMask.SetTransformActive(i, true);
        fullMask = SaveAsset(fullMask, $"{dir}/{name}_ClipMask.mask");

        // ---- 2. clips ----------------------------------------------------------------
        var defaults = imp.defaultClipAnimations;
        var clips = new List<ModelImporterClipAnimation>();
        foreach (var ci in man.clips)
        {
            var src = defaults.FirstOrDefault(d => d.takeName == ci.name || d.takeName.EndsWith("|" + ci.name));
            if (src == null) { Debug.LogWarning($"{name}: clip {ci.name} not found in fbx"); continue; }
            // frame numbers in the manifest count from the take's own first frame
            float f0 = src.firstFrame;
            clips.Add(MakeClip(src, ci.name, f0, f0 + ci.frames, ci.loop, ci.events, fullMask));
            if (ci.splits != null)
                foreach (var s in ci.splits)
                    clips.Add(MakeClip(src, s.name, f0 + s.start, f0 + s.end, s.loop,
                        ci.events?.Where(e => e.frame >= s.start && e.frame <= s.end)
                            .Select(e => new EventInfo { frame = e.frame - s.start, function = e.function }).ToArray(),
                        fullMask));
        }
        imp.clipAnimations = clips.ToArray();
        imp.SaveAndReimport();

        var byName = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);

        // ---- 3. upper-body mask --------------------------------------------------------
        var upper = new AvatarMask();
        foreach (AvatarMaskBodyPart part in Enum.GetValues(typeof(AvatarMaskBodyPart)))
        {
            if (part == AvatarMaskBodyPart.LastBodyPart) continue;
            bool on = part == AvatarMaskBodyPart.Head || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                   || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers
                   || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
            upper.SetHumanoidBodyPartActive(part, on);
        }
        upper.AddTransformPath(model.transform, true);
        for (int i = 0; i < upper.transformCount; i++)
        {
            string leaf = upper.GetTransformPath(i).Split('/').Last();
            upper.SetTransformActive(i, leaf.Contains("Sleeve") || leaf.Contains("Fringe") || leaf.Contains("HandWeapon"));
        }
        upper = SaveAsset(upper, $"{dir}/{name}_UpperBody.mask");

        // ---- 4. animator controller -------------------------------------------------------
        string ctrlPath = $"{dir}/{name}_Animator.controller";
        // emptied and refilled, not deleted: the player prefabs point at it
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        else
        {
            ctrl.layers = new AnimatorControllerLayer[0];
            ctrl.parameters = new AnimatorControllerParameter[0];
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(ctrlPath)) if (sub != null && sub != ctrl) UnityEngine.Object.DestroyImmediate(sub, true);
            ctrl.AddLayer("Base Layer");
        }
        AddParam(ctrl, "Speed", AnimatorControllerParameterType.Float);
        AddParam(ctrl, "RunAnimSpeed", AnimatorControllerParameterType.Float, 1f);
        AddParam(ctrl, "Grounded", AnimatorControllerParameterType.Bool, 1f);
        AddParam(ctrl, "Jump", AnimatorControllerParameterType.Trigger);
        AddParam(ctrl, "Weapon", AnimatorControllerParameterType.Int);
        AddParam(ctrl, "Fire", AnimatorControllerParameterType.Trigger);

        // base layer: locomotion + jump
        var baseSm = ctrl.layers[0].stateMachine;
        var loco = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(byName["Idle"], 0f);
        tree.AddChild(byName["Run"], 1f);
        loco.speedParameter = "RunAnimSpeed";
        loco.speedParameterActive = true;
        baseSm.defaultState = loco;

        var jStart = AddState(baseSm, byName, "Jump_Start");
        var jAir = AddState(baseSm, byName, "Jump_Air");
        var jLand = AddState(baseSm, byName, "Jump_Land");
        // the player leaves the ground the moment they press: skip the crouch before the leap
        var t = loco.AddTransition(jStart); Cond(t, AnimatorConditionMode.If, 0, "Jump"); Fade(t, 0.08f); t.offset = JumpSkip;
        t = loco.AddTransition(jAir); Cond(t, AnimatorConditionMode.IfNot, 0, "Grounded"); Fade(t, 0.2f);
        t = jStart.AddTransition(jAir); Fade(t, 0.15f, 0.9f);
        t = jStart.AddTransition(jLand); Cond(t, AnimatorConditionMode.If, 0, "Grounded"); Fade(t, 0.08f, 0.6f);
        t = jAir.AddTransition(jLand); Cond(t, AnimatorConditionMode.If, 0, "Grounded"); Fade(t, 0.06f);
        t = jLand.AddTransition(loco); Fade(t, 0.2f, 0.75f);
        t = jLand.AddTransition(loco); Cond(t, AnimatorConditionMode.Greater, 0.1f, "Speed"); Fade(t, 0.15f, 0.25f);

        // hopping on: off again before the landing has played out
        t = jLand.AddTransition(jStart); Cond(t, AnimatorConditionMode.If, 0, "Jump"); Fade(t, 0.1f); t.offset = JumpSkip;
        t = jLand.AddTransition(jAir); Cond(t, AnimatorConditionMode.IfNot, 0, "Grounded"); Fade(t, 0.15f);

        // upper-body layer
        ctrl.AddLayer("UpperBody");
        var layers = ctrl.layers;
        layers[1].avatarMask = upper;
        layers[1].defaultWeight = 1f;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        ctrl.layers = layers;
        var up = ctrl.layers[1].stateMachine;
        var empty = up.AddState("Empty");
        up.defaultState = empty;

        var holds = man.clips.Where(c => c.layer == "upper" && c.loop).Select(c => c.name).ToList();
        var weaponDoc = new List<string>();
        for (int i = 0; i < holds.Count; i++)
        {
            int w = i + 1;
            var hold = AddState(up, byName, holds[i]);
            var e = up.AddEntryTransition(hold); Cond(e, AnimatorConditionMode.Equals, w, "Weapon");
            var x = hold.AddExitTransition(); Cond(x, AnimatorConditionMode.NotEqual, w, "Weapon"); Fade(x, 0.2f);
            weaponDoc.Add($"{w} = {holds[i]}");
            string prefix = holds[i].Split('_')[0];
            if (byName.ContainsKey(prefix + "_Fire"))
            {
                var fire = AddState(up, byName, prefix + "_Fire");
                var a = up.AddAnyStateTransition(fire);
                Cond(a, AnimatorConditionMode.If, 0, "Fire"); Cond(a, AnimatorConditionMode.Equals, w, "Weapon");
                a.canTransitionToSelf = true; Fade(a, 0.04f);
                var back = fire.AddTransition(hold); Fade(back, 0.12f, 0.85f);
            }
        }
        var noWeapon = empty.AddExitTransition(); Cond(noWeapon, AnimatorConditionMode.NotEqual, 0, "Weapon"); Fade(noWeapon, 0.2f);

        // one-shot attacks / throws: a trigger with the clip's name, then back to whatever Weapon selects
        foreach (var ci in man.clips.Where(c => c.layer == "upper" && !c.loop && !c.name.EndsWith("_Fire")))
        {
            AddParam(ctrl, ci.name, AnimatorControllerParameterType.Trigger);
            var st = AddState(up, byName, ci.name);
            float skip = Quicken(st, ci, man.fps);
            var a = up.AddAnyStateTransition(st); Cond(a, AnimatorConditionMode.If, 0, ci.name); Fade(a, 0.06f); a.offset = skip;
            var x = st.AddExitTransition(); Fade(x, 0.18f, 0.88f);

            // Standing still: the base layer plays the same clip as well, so the attack gets its
            // spine twist, lunge and footwork. Running: only the arms and head (upper layer) play it
            // and the legs keep running. A trigger is cleared only after every layer has evaluated,
            // so one trigger starts both.
            var bs = AddState(baseSm, byName, ci.name);
            Quicken(bs, ci, man.fps);
            var ba = baseSm.AddAnyStateTransition(bs);
            Cond(ba, AnimatorConditionMode.If, 0, ci.name);
            Cond(ba, AnimatorConditionMode.Less, 0.1f, "Speed");
            Cond(ba, AnimatorConditionMode.If, 0, "Grounded");
            ba.canTransitionToSelf = false; Fade(ba, 0.06f); ba.offset = skip;
            var bDone = bs.AddTransition(loco); Fade(bDone, 0.2f, 0.88f);
            var bMove = bs.AddTransition(loco); Cond(bMove, AnimatorConditionMode.Greater, 0.3f, "Speed"); Fade(bMove, 0.2f);
        }

        EditorUtility.SetDirty(ctrl);
        Debug.Log($"Raygun Rush: {name} set up. Controller {ctrlPath}. Weapon values: 0 = none, {string.Join(", ", weaponDoc)}. " +
                  $"Run cycle is foot-locked at {man.run_speed_mps:0.00} m/s; set RunAnimSpeed = moveSpeed / {man.run_speed_mps:0.00}.");
    }

    const float JumpSkip = 0.35f;

    /// <summary>The game hits or throws at most 0.1 s after the button: play an attack faster and start it part-way into
    /// the wind-up, so that its contact or release frame comes then. Returns where to start (fraction of the clip).</summary>
    const float AttackSpeed = 1.6f, AttackIn = 0.12f;
    static float Quicken(AnimatorState s, ClipInfo ci, int fps)
    {
        s.speed = AttackSpeed;
        if (ci.events == null || ci.events.Length == 0) return 0f;
        return Mathf.Max(0f, ci.events[0].frame / (float)fps - AttackIn * AttackSpeed) * fps / ci.frames;
    }

    static ModelImporterClipAnimation MakeClip(ModelImporterClipAnimation src, string name, float first, float last,
                                               bool loop, EventInfo[] events, AvatarMask mask)
    {
        var c = new ModelImporterClipAnimation
        {
            takeName = src.takeName,
            name = name,
            firstFrame = first,
            lastFrame = last,
            loopTime = loop,
            loopPose = false,          // loops are baked so the last frame matches the first
            lockRootRotation = true,
            lockRootHeightY = true,
            lockRootPositionXZ = true,
            keepOriginalOrientation = true,
            keepOriginalPositionY = true,
            keepOriginalPositionXZ = true,
            heightFromFeet = false,
            maskType = ClipAnimationMaskType.CopyFromOther,
            maskSource = mask,
        };
        float len = Mathf.Max(1f, last - first);
        if (events != null)
            c.events = events.Select(e => new AnimationEvent { time = e.frame / len, functionName = e.function }).ToArray();
        return c;
    }

    static T SaveAsset<T>(T obj, string path) where T : UnityEngine.Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old == null) { AssetDatabase.CreateAsset(obj, path); return AssetDatabase.LoadAssetAtPath<T>(path); }
        string name = old.name;
        EditorUtility.CopySerialized(obj, old);
        old.name = name;
        EditorUtility.SetDirty(old);
        return old;
    }

    static AnimatorState AddState(AnimatorStateMachine sm, Dictionary<string, AnimationClip> clips, string clip)
    {
        var s = sm.AddState(clip);
        if (clips.TryGetValue(clip, out var c)) s.motion = c;
        else Debug.LogWarning("Raygun Rush: missing clip " + clip);
        return s;
    }

    static void AddParam(AnimatorController c, string name, AnimatorControllerParameterType type, float def = 0f)
    {
        if (c.parameters.Any(p => p.name == name)) return;
        c.AddParameter(new AnimatorControllerParameter
        {
            name = name, type = type, defaultFloat = def, defaultBool = def > 0.5f, defaultInt = (int)def
        });
    }

    static void Cond(AnimatorTransitionBase t, AnimatorConditionMode mode, float threshold, string param) => t.AddCondition(mode, threshold, param);

    static void Fade(AnimatorStateTransition t, float duration, float exitTime = -1f)
    {
        t.duration = duration;
        t.hasFixedDuration = true;
        t.hasExitTime = exitTime >= 0f;
        if (exitTime >= 0f) t.exitTime = exitTime;
        t.interruptionSource = TransitionInterruptionSource.Destination;
    }
}
