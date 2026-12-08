using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Brings the shared hero Animator Controller and the Animation Library up to date with every HeroAnimation:
/// a generic 1 s clip per animation (writes animationId + progress), a state with its Speed_ parameter,
/// and the transitions the battle uses. Safe to run again: only what is missing is added.
///
///   Idle ⇄ Run        (bool Running, the melee dash)
///   Idle ⇄ Stunned    (bool Stunned)
///   Idle → Cast, Dodge, Victory   (triggers; Cast and Dodge return to Idle)
///   Run  → Attack, Hit; Stunned → Hit, Death (Any State)
/// Walk has a clip and a state but no transitions: town walkers play its frames directly.
/// </summary>
public static class HeroAnimatorSetup
{
    const string Folder = "Assets/Animations/Hero";
    const string ControllerPath = Folder + "/Hero.controller";
    const string LibraryPath = Folder + "/HeroAnimationLibrary.asset";

    static readonly HashSet<HeroAnimation> Looping = new HashSet<HeroAnimation>
        { HeroAnimation.Idle, HeroAnimation.Walk, HeroAnimation.Run, HeroAnimation.Stunned, HeroAnimation.Victory };

    [MenuItem("Tools/Heroes/Update Hero Animator")]
    public static void Run() => Debug.Log(Apply());

    public static string Apply()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var lib = AssetDatabase.LoadAssetAtPath<HeroAnimationLibrary>(LibraryPath);
        if (controller == null || lib == null) return "Hero animator: controller or library not found";
        var log = new List<string>();

        // ---- clips
        var clips = new Dictionary<HeroAnimation, AnimationClip>();
        foreach (HeroAnimation a in System.Enum.GetValues(typeof(HeroAnimation)))
        {
            string path = $"{Folder}/Hero_{a}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = $"Hero_{a}" };
                var id = AnimationCurve.Constant(0f, 1f, (int)a);
                for (int k = 0; k < id.keys.Length; k++) AnimationUtility.SetKeyBroken(id, k, true);
                for (int k = 0; k < id.keys.Length; k++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(id, k, AnimationUtility.TangentMode.Constant);
                    AnimationUtility.SetKeyRightTangentMode(id, k, AnimationUtility.TangentMode.Constant);
                }
                clip.SetCurve("", typeof(HeroSpriteAnimator), "animationId", id);
                clip.SetCurve("", typeof(HeroSpriteAnimator), "progress", AnimationCurve.Linear(0f, 0f, 1f, 1f));
                AssetDatabase.CreateAsset(clip, path);
                log.Add($"clip {clip.name}");
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime != Looping.Contains(a))
            {
                settings.loopTime = Looping.Contains(a);
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
            }
            clips[a] = clip;
        }

        // ---- parameters
        void Param(string name, AnimatorControllerParameterType type, float def = 0f)
        {
            if (controller.parameters.Any(p => p.name == name)) return;
            controller.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = def });
            log.Add($"param {name}");
        }
        foreach (HeroAnimation a in System.Enum.GetValues(typeof(HeroAnimation)))
            Param(HeroSpriteAnimator.SpeedParameter(a), AnimatorControllerParameterType.Float, 1f);
        Param("Running", AnimatorControllerParameterType.Bool);
        Param("Stunned", AnimatorControllerParameterType.Bool);
        Param("Cast", AnimatorControllerParameterType.Trigger);
        Param("Dodge", AnimatorControllerParameterType.Trigger);
        Param("Victory", AnimatorControllerParameterType.Trigger);

        // ---- states
        var sm = controller.layers[0].stateMachine;
        AnimatorState State(HeroAnimation a, Vector3 pos)
        {
            var s = sm.states.Select(c => c.state).FirstOrDefault(x => x.name == a.ToString());
            if (s != null) return s;
            s = sm.AddState(a.ToString(), pos);
            s.motion = clips[a];
            s.speedParameterActive = true;
            s.speedParameter = HeroSpriteAnimator.SpeedParameter(a);
            s.writeDefaultValues = true;
            log.Add($"state {a}");
            return s;
        }
        var idle = State(HeroAnimation.Idle, Vector3.zero);
        var attack = State(HeroAnimation.Attack, Vector3.zero);
        var hit = State(HeroAnimation.Hit, Vector3.zero);
        State(HeroAnimation.Walk, new Vector3(250, 420));
        var run = State(HeroAnimation.Run, new Vector3(500, 420));
        var cast = State(HeroAnimation.Cast, new Vector3(-250, 300));
        var dodge = State(HeroAnimation.Dodge, new Vector3(-250, 380));
        var stunned = State(HeroAnimation.Stunned, new Vector3(-250, 460));
        var victory = State(HeroAnimation.Victory, new Vector3(-250, 540));

        // ---- transitions (instant, like the existing ones)
        void Link(AnimatorState from, AnimatorState to, string param, AnimatorConditionMode mode, bool exitTime = false)
        {
            bool exists = from.transitions.Any(t => t.destinationState == to &&
                (param == null ? t.conditions.Length == 0 : t.conditions.Any(c => c.parameter == param && c.mode == mode)));
            if (exists) return;
            var tr = from.AddTransition(to);
            tr.duration = 0f;
            tr.hasFixedDuration = true;
            tr.hasExitTime = exitTime;
            tr.exitTime = 1f;
            if (param != null) tr.AddCondition(mode, 0f, param);
            log.Add($"{from.name} → {to.name}" + (param != null ? $" ({param})" : " (end)"));
        }
        Link(idle, run, "Running", AnimatorConditionMode.If);
        Link(run, idle, "Running", AnimatorConditionMode.IfNot);
        Link(run, attack, "Attack", AnimatorConditionMode.If);
        Link(run, hit, "Hit", AnimatorConditionMode.If);

        Link(idle, stunned, "Stunned", AnimatorConditionMode.If);
        Link(stunned, idle, "Stunned", AnimatorConditionMode.IfNot);
        Link(stunned, hit, "Hit", AnimatorConditionMode.If);

        Link(idle, cast, "Cast", AnimatorConditionMode.If);
        Link(cast, hit, "Hit", AnimatorConditionMode.If);
        Link(cast, idle, null, 0, exitTime: true);

        Link(idle, dodge, "Dodge", AnimatorConditionMode.If);
        Link(stunned, dodge, "Dodge", AnimatorConditionMode.If);   // a dazed hero can still be missed
        Link(dodge, idle, null, 0, exitTime: true);

        Link(idle, victory, "Victory", AnimatorConditionMode.If);

        EditorUtility.SetDirty(controller);

        // ---- library entries (art notes shown in the Hero Creator)
        void Entry(HeroAnimation a, float fps, string notes, params (string name, float at, string what)[] events)
        {
            if (lib.Get(a) != null) return;
            lib.animations.Add(new HeroAnimationLibrary.Entry
            {
                animation = a, clip = clips[a], defaultFps = fps, notes = notes, optional = true,
                events = events.Select(e => new HeroAnimationLibrary.EventInfo { name = e.name, defaultPosition = e.at, description = e.what }).ToList(),
            });
            log.Add($"library {a}");
        }
        Entry(HeroAnimation.Walk, 10, "Calm walk cycle in place (town). Loops.");
        Entry(HeroAnimation.Run, 14, "Sprint in place, leaning forward (the melee dash). Loops.");
        Entry(HeroAnimation.Cast, 12, "Spell pose for skills that aren't attacks; the peak frame carries the Cast event.",
              ("Cast", 0.5f, "The spell goes off (its effect plays)."));
        Entry(HeroAnimation.Dodge, 12, "Quick sidestep / hop back when an attack misses. Returns to Idle.");
        Entry(HeroAnimation.Stunned, 8, "Dazed sway while stunned (the game draws the stars). Loops.");
        Entry(HeroAnimation.Victory, 10, "Cheer when the team wins: an intro, then loops from Loop From.");
        EditorUtility.SetDirty(lib);

        AssetDatabase.SaveAssets();
        return log.Count == 0 ? "Hero animator: already up to date" : "Hero animator updated:\n  " + string.Join("\n  ", log);
    }
}
