// PlayerAnimatorBuilder.cs  ->  Assets/Editor/PlayerAnimatorBuilder.cs   (la carpeta DEBE llamarse "Editor")
// Uso: menú  Tools > FanGame > Crear Animator del jugador
//
// Toma el FBX que contiene los clips, busca cada clip por su nombre (sin el prefijo
// "SK_M_Med_Soldier_04|") y genera un Animator Controller con:
//   - Capa base: locomoción (idle -> jog -> sprint en un solo blend tree), agachado (Crouch, 8 direcciones),
//     salto, caída, vault y mantle
//   - Capa "SlideLower": slide solo para cuerpo y piernas (Avatar Mask)
//   - Capa "SlideUpper": brazos en idle mientras te deslizas (Avatar Mask), sin arma
//   - Capa "Landing": golpe de aterrizaje aditivo (parado y en movimiento). El PlayerController elige con LandTime
//     en qué punto del clip empieza y cuánto dura (landClipStart / landPlaySeconds)
//   - Pico (bool usePickaxe del PlayerController): estados PickLocomotion y PickCrouch en la capa base, y las capas
//     PickHold (sacar/sostener), PickSwing (golpes 1 y 2) y HeadIdle (la cabeza siempre con el movimiento del idle)
//   - IK Pass activado en la capa Base (lo necesita FootTurnIK para los pasos al girar estando quieto)

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class PlayerAnimatorBuilder : EditorWindow
{
    // Clips que se marcan con Loop Time (solo se activa, nunca se desactiva).
    static readonly HashSet<string> LoopClips = new HashSet<string>
    {
        "NoWep_Stand_Idle_Loop",
        "M_Jog_NoWep_N_NoAdditive", "M_Jog_NoWep_NE_Core", "M_Jog_NoWep_E_NoAdditive", "M_Jog_NoWep_SE_Core",
        "M_Jog_NoWep_S_NoAdditive", "M_Jog_NoWep_SW_Core", "M_Jog_NoWep_W_NoAdditive", "M_Jog_NoWep_NW_Core",
        "Walk_N_NoWeapon", "Walk_E_NoWeapon", "Walk_SE_NoWeapon", "Walk_S_NoWeapon", "Walk_SW_NoWeapon", "Walk_W_NoWeapon",
        "Sprint_Default",
        "Falling_loop", "NoWep_InAir_Fall_Loop_Lvl2", "NoWep_InAir_Fall_Loop_Lvl3", "Tac_JumpFall",
        "KneeSliding",
        "Crouch_NoWep_CMM",
        "Crouch_NoWeapon_N_NoAdditive", "Crouch_NoWeapon_NE_NoAdditive", "Crouch_NoWeapon_E_NoAdditive", "Crouch_NoWeapon_SE_NoAdditive",
        "Crouch_NoWeapon_S_NoAdditive", "Crouch_NoWeapon_SW_NoAdditive", "Crouch_NoWeapon_W_NoAdditive", "Crouch_NoWeapon_NW_NoAdditive",
        // Pico
        "M_Melee_TwoHanded", "Crouch_TwoHanded_Melee_CMM", "Crouch_THMelee_E_Core",
        "M_Jog_Melee_Twohanded_N_Core", "M_Jog_Melee_Twohanded_NE_Core", "M_Jog_Melee_Twohanded_E_Core", "M_Jog_Melee_Twohanded_SE_Core",
        "M_Jog_Melee_Twohanded_S_Core", "M_Jog_Melee_Twohanded_SW_Core", "M_Jog_Melee_Twohanded_W_Core", "M_Jog_Melee_Twohanded_NW_Core",
    };

    // Clips aditivos: se les activa "Additive Reference Pose" en el frame 0
    static readonly HashSet<string> AdditiveClips = new HashSet<string>
    {
        "JumpLand_NoWep_CMM_Additive",
        "JumpLandMoving_NoWep_CMM_Additive",
    };

    // Clips opcionales: si no existen no se avisa; el controller funciona igual sin ellos
    static readonly HashSet<string> OptionalClips = new HashSet<string>
    {
        "Fall_to_TacticalSprint",
        "JumpLandMoving_NoWep_CMM_Additive", // si falta, el aterrizaje usa siempre el clip de parado
    };

    [MenuItem("Tools/FanGame/Crear Animator del jugador")]
    static void Open()
    {
        GetWindow<PlayerAnimatorBuilder>("Animator Builder");
    }

    GameObject model;
    AnimatorController existingController;
    string controllerName = "PlayerAnimator";
    bool setLoops = true;
    bool setAdditive = true;

    void OnGUI()
    {
        EditorGUILayout.Space();
        model = (GameObject)EditorGUILayout.ObjectField("FBX con las animaciones", model, typeof(GameObject), false);
        controllerName = EditorGUILayout.TextField("Nombre del controller", controllerName);
        setLoops = EditorGUILayout.ToggleLeft("Activar Loop Time en los clips que repiten", setLoops);
        setAdditive = EditorGUILayout.ToggleLeft("Configurar el clip aditivo de aterrizaje (pose de referencia = frame 0)", setAdditive);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Ajustar Animator existente", EditorStyles.boldLabel);
        existingController = (AnimatorController)EditorGUILayout.ObjectField(
            "Animator Controller", existingController, typeof(AnimatorController), false);
        using (new EditorGUI.DisabledScope(existingController == null))
        {
            if (GUILayout.Button("Corregir salto de sprint (sin regenerar)", GUILayout.Height(28)))
                FixSprintJumpLanding();
        }
        EditorGUILayout.HelpBox(
            "Esta corrección solo cambia las transiciones de aterrizaje de TacJump_start y Tac_JumpFall que iban a Fall_to_TacticalSprint; el resto del controller y sus capas personalizadas se conservan.",
            MessageType.Info);
        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(model == null))
        {
            if (GUILayout.Button("Generar Animator", GUILayout.Height(32)))
                Build();
            if (GUILayout.Button("Listar clips del FBX en la Console"))
                LogClips();
        }
    }

    static AnimatorState FindState(AnimatorStateMachine machine, string stateName)
    {
        if (machine == null) return null;

        foreach (ChildAnimatorState child in machine.states)
            if (child.state != null && child.state.name == stateName)
                return child.state;

        foreach (ChildAnimatorStateMachine childMachine in machine.stateMachines)
        {
            AnimatorState found = FindState(childMachine.stateMachine, stateName);
            if (found != null) return found;
        }

        return null;
    }

    void FixSprintJumpLanding()
    {
        if (existingController == null || existingController.layers.Length == 0)
        {
            EditorUtility.DisplayDialog(
                "Animator Builder",
                "Asigna un Animator Controller existente válido.",
                "OK");
            return;
        }

        AnimatorStateMachine baseMachine = existingController.layers[0].stateMachine;
        AnimatorState tacJump = FindState(baseMachine, "TacJump_start");
        AnimatorState tacFall = FindState(baseMachine, "Tac_JumpFall");
        AnimatorState fallToSprint = FindState(baseMachine, "Fall_to_TacticalSprint");
        AnimatorState locomotion = FindState(baseMachine, "Locomotion");

        if (tacJump == null || tacFall == null || fallToSprint == null || locomotion == null)
        {
            EditorUtility.DisplayDialog(
                "Animator Builder",
                "No encontré los estados TacJump_start, Tac_JumpFall, Fall_to_TacticalSprint y Locomotion en la capa base. No se modificó el controller.",
                "OK");
            return;
        }

        int changed = RedirectLandingTransition(tacJump, fallToSprint, locomotion);
        changed += RedirectLandingTransition(tacFall, fallToSprint, locomotion);

        if (changed == 0)
        {
            EditorUtility.DisplayDialog(
                "Animator Builder",
                "No encontré transiciones de aterrizaje de esos estados hacia Fall_to_TacticalSprint. No se modificó nada.",
                "OK");
            return;
        }

        EditorUtility.SetDirty(existingController);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog(
            "Animator Builder",
            "Corregidas " + changed + " transiciones. Al aterrizar tras el salto de sprint, el Animator vuelve directamente a Locomotion y evita el clip JogToTacSprint. El resto del controller se conservó.",
            "OK");
    }

    static int RedirectLandingTransition(
        AnimatorState from,
        AnimatorState fallToSprint,
        AnimatorState locomotion)
    {
        int changed = 0;
        foreach (AnimatorStateTransition transition in from.transitions)
        {
            if (transition.destinationState != fallToSprint)
                continue;

            transition.destinationState = locomotion;
            changed++;
        }
        return changed;
    }

    // ------------------------------------------------------------------------------------------

    static string Short(string clipName)
    {
        int i = clipName.LastIndexOf('|');
        return i >= 0 ? clipName.Substring(i + 1) : clipName;
    }

    // Si un clip se llama distinto en tu FBX, escríbelo aquí:
    //   "nombre que busca el builder"  ->  "nombre real en tu FBX" (lo que va después del |)
    static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
    {
        { "Fall_to_TacticalSprint", "JogToTacSprint" },
    };

    // Minúsculas y solo letras/números: "Fall_To_Tactical Sprint" == "fall_to_tacticalsprint"
    static string Normalize(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in s)
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    static Dictionary<string, AnimationClip> LoadClips(string modelPath)
    {
        var dict = new Dictionary<string, AnimationClip>();
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
        {
            var clip = asset as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__"))
                dict[Short(clip.name)] = clip;
        }
        return dict;
    }

    // Orden de búsqueda: 1) nombre exacto  2) alias  3) igual ignorando mayúsculas y símbolos
    //                    4) un único clip que lo contenga (por ejemplo "Nombre.001")
    static AnimationClip FindClip(Dictionary<string, AnimationClip> clips, string wanted, out string usedName)
    {
        usedName = wanted;
        AnimationClip c;
        if (clips.TryGetValue(wanted, out c)) return c;

        string alias;
        if (Aliases.TryGetValue(wanted, out alias) && clips.TryGetValue(alias, out c))
        {
            usedName = alias;
            return c;
        }

        string w = Normalize(wanted);
        foreach (var kv in clips)
        {
            if (Normalize(kv.Key) == w)
            {
                usedName = kv.Key;
                return kv.Value;
            }
        }

        AnimationClip only = null;
        string onlyName = null;
        int count = 0;
        foreach (var kv in clips)
        {
            if (Normalize(kv.Key).Contains(w))
            {
                only = kv.Value;
                onlyName = kv.Key;
                count++;
            }
        }
        if (count == 1)
        {
            usedName = onlyName;
            return only;
        }

        return null;
    }

    // Nombres del FBX que se parecen a uno que no se encontró (para la Console)
    static List<string> SimilarNames(Dictionary<string, AnimationClip> clips, string wanted)
    {
        var tokens = new List<string>();
        foreach (var t in wanted.Split('_'))
            if (t.Length >= 4) tokens.Add(t.ToLowerInvariant());

        var result = new List<string>();
        foreach (var key in clips.Keys)
        {
            string k = key.ToLowerInvariant();
            foreach (var t in tokens)
            {
                if (k.Contains(t))
                {
                    result.Add(key);
                    break;
                }
            }
            if (result.Count >= 15) break;
        }
        if (result.Count == 0) result.Add("(ninguno; usa el botón 'Listar clips del FBX')");
        return result;
    }

    void LogClips()
    {
        var names = new List<string>(LoadClips(AssetDatabase.GetAssetPath(model)).Keys);
        names.Sort();
        Debug.Log("[Animator Builder] Clips en el FBX (" + names.Count + "):\n" + string.Join("\n", names));
    }

    static void ApplyImportSettings(string modelPath, bool loops, bool additive)
    {
        var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null) return;

        var clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;

        bool changed = false;
        foreach (var c in clips)
        {
            string n = Short(c.name);

            if (loops && LoopClips.Contains(n) && !c.loopTime)
            {
                c.loopTime = true;
                changed = true;
            }

            if (additive && AdditiveClips.Contains(n) && !c.hasAdditiveReferencePose)
            {
                c.hasAdditiveReferencePose = true;
                c.additiveReferencePoseFrame = 0f;
                changed = true;
            }
        }

        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport(); // se hace ANTES de cargar los clips
        }
    }

    // ---- condiciones y transiciones ----------------------------------------------------------

    struct Cond
    {
        public string param;
        public AnimatorConditionMode mode;
        public float value;
    }

    static Cond Is(string p)  { return new Cond { param = p, mode = AnimatorConditionMode.If }; }      // bool true / trigger
    static Cond Not(string p) { return new Cond { param = p, mode = AnimatorConditionMode.IfNot }; }   // bool false
    static Cond Gt(string p, float v) { return new Cond { param = p, mode = AnimatorConditionMode.Greater, value = v }; }

    // Tiempo normalizado en el que debe empezar la transición para que el blend termine justo cuando acaba el clip
    static float End(AnimatorState s, float blendSeconds)
    {
        float len = (s != null && s.motion != null) ? s.motion.averageDuration : 1f;
        return Mathf.Clamp01(1f - blendSeconds / Mathf.Max(0.05f, len));
    }

    // Tiempo normalizado equivalente a "N segundos después de empezar" el clip
    static float After(AnimatorState s, float seconds)
    {
        float len = (s != null && s.motion != null) ? s.motion.averageDuration : 1f;
        return Mathf.Clamp(seconds / Mathf.Max(0.05f, len), 0f, 0.95f);
    }

    // exitTime = -1  -> sin Has Exit Time (solo por condiciones)
    // exitTime >= 0  -> con Has Exit Time en ese valor normalizado
    static void Link(AnimatorState from, AnimatorState to, float exitTime, float duration, params Cond[] conds)
    {
        if (from == null || to == null) return;

        var t = from.AddTransition(to);
        t.hasExitTime = exitTime >= 0f;
        if (t.hasExitTime) t.exitTime = exitTime;
        t.hasFixedDuration = true;
        t.duration = duration;
        foreach (var c in conds)
            t.AddCondition(c.mode, c.value, c.param);
    }

    // ------------------------------------------------------------------------------------------

    void Build()
    {
        string modelPath = AssetDatabase.GetAssetPath(model);
        if (setLoops || setAdditive) ApplyImportSettings(modelPath, setLoops, setAdditive);

        // Cargar clips del FBX, indexados por nombre corto
        var clips = LoadClips(modelPath);

        if (clips.Count == 0)
        {
            EditorUtility.DisplayDialog("Animator Builder", "Ese FBX no tiene clips de animación.", "OK");
            return;
        }

        var missing = new List<string>();
        var substituted = new List<string>();
        AnimationClip Clip(string n)
        {
            string used;
            var c = FindClip(clips, n, out used);
            if (c == null)
            {
                if (!OptionalClips.Contains(n)) missing.Add(n);
                return null;
            }
            if (used != n) substituted.Add(n + "  ->  " + used);
            return c;
        }

        // Crear el controller junto al FBX
        string folder = System.IO.Path.GetDirectoryName(modelPath).Replace('\\', '/');
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + controllerName + ".controller");
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;

        // ---- Parámetros ----
        foreach (var f in new[] { "MoveX", "MoveY", "Speed", "SprintAmount", "FallTime" })
            ctrl.AddParameter(f, AnimatorControllerParameterType.Float);
        // LandTime: tiempo normalizado del clip de aterrizaje, lo escribe el PlayerController (por defecto 1 = terminado)
        ctrl.AddParameter(new AnimatorControllerParameter
        {
            name = "LandTime", type = AnimatorControllerParameterType.Float, defaultFloat = 1f
        });
        ctrl.AddParameter(new AnimatorControllerParameter
        {
            name = "IsGrounded", type = AnimatorControllerParameterType.Bool, defaultBool = true
        });
        foreach (var b in new[] { "IsSprinting", "IsSliding", "IsCrouching", "HasPickaxe" })
            ctrl.AddParameter(b, AnimatorControllerParameterType.Bool);
        foreach (var t in new[] { "Jump", "Land", "Vault", "Mantle", "PickEquip", "PickSwing1", "PickSwing2", "PickBounce" })
            ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        // ---- Funciones para crear estados y capas ----
        AnimatorState StIn(AnimatorStateMachine machine, string name, string clipName, float x, float y)
        {
            var c = Clip(clipName);
            if (c == null) return null;
            var s = machine.AddState(name, new Vector3(x, y, 0));
            s.motion = c;
            return s;
        }

        AnimatorState BT(string name, float x, float y, out BlendTree tree)
        {
            tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
            };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            var s = sm.AddState(name, new Vector3(x, y, 0));
            s.motion = tree;
            return s;
        }

        void Add(BlendTree tree, string clipName, float x, float y)
        {
            var c = Clip(clipName);
            if (c != null) tree.AddChild(c, new Vector2(x, y));
        }

        AvatarMask GetMask(string maskName, params AvatarMaskBodyPart[] active)
        {
            string p = folder + "/" + maskName + ".mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(p);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, p);
            }
            var set = new HashSet<AvatarMaskBodyPart>(active);
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, set.Contains((AvatarMaskBodyPart)i));
            EditorUtility.SetDirty(mask);
            return mask;
        }

        AnimatorStateMachine NewLayer(string name, AvatarMask mask, AnimatorLayerBlendingMode mode)
        {
            ctrl.AddLayer(name);
            var layers = ctrl.layers;
            var layer = layers[layers.Length - 1];
            layer.defaultWeight = 1f;
            layer.blendingMode = mode;
            layer.avatarMask = mask;
            ctrl.layers = layers;
            return ctrl.layers[ctrl.layers.Length - 1].stateMachine;
        }

        bool Has(string n)
        {
            string u;
            return FindClip(clips, n, out u) != null;
        }

        // Primer clip que exista de la lista (por ejemplo, si falta la versión agachado usa la de pie)
        AnimatorState StInAny(AnimatorStateMachine machine, string name, string[] candidates, float x, float y)
        {
            foreach (var cand in candidates)
            {
                if (!Has(cand)) continue;
                if (cand != candidates[0]) substituted.Add(candidates[0] + "  ->  " + cand + "  (no estaba en el FBX)");
                return StIn(machine, name, cand, x, y);
            }
            return StIn(machine, name, candidates[0], x, y); // no existe ninguno: se avisa como faltante
        }

        // Pose de un solo cuadro dentro de un blend tree con ciclos de matchSeconds.
        // Un blend tree iguala la duración de sus clips; sin este Time Scale la pose (unos milisegundos) aceleraría los ciclos al mezclarse.
        void AddPose(BlendTree tree, string clipName, float x, float y, float matchSeconds)
        {
            var c = Clip(clipName);
            if (c == null) return;
            tree.AddChild(c, new Vector2(x, y));
            var kids = tree.children;
            kids[kids.Length - 1].timeScale = Mathf.Clamp(c.averageDuration / Mathf.Max(0.1f, matchSeconds), 0.01f, 1f);
            tree.children = kids;
        }

        // Mismo clip en espejo (el rig es Humanoid)
        void AddMirrored(BlendTree tree, string clipName, float x, float y)
        {
            var c = Clip(clipName);
            if (c == null) return;
            tree.AddChild(c, new Vector2(x, y));
            var kids = tree.children;
            kids[kids.Length - 1].mirror = true;
            tree.children = kids;
        }

        const float D = 0.707f;

        // =========================== CAPA BASE ===========================

        // Locomoción: idle (0,0) -> jog (radio 1, 8 direcciones) -> sprint (0,2)
        // MoveY crece con la velocidad real, así idle -> sprint es una aceleración continua.
        BlendTree locoTree;
        var loco = BT("Locomotion", 300, 100, out locoTree);
        Add(locoTree, "NoWep_Stand_Idle_Loop", 0, 0);
        Add(locoTree, "M_Jog_NoWep_N_NoAdditive", 0, 1);
        Add(locoTree, "M_Jog_NoWep_NE_Core", D, D);
        Add(locoTree, "M_Jog_NoWep_E_NoAdditive", 1, 0);
        Add(locoTree, "M_Jog_NoWep_SE_Core", D, -D);
        Add(locoTree, "M_Jog_NoWep_S_NoAdditive", 0, -1);
        Add(locoTree, "M_Jog_NoWep_SW_Core", -D, -D);
        Add(locoTree, "M_Jog_NoWep_W_NoAdditive", -1, 0);
        Add(locoTree, "M_Jog_NoWep_NW_Core", -D, D);
        Add(locoTree, "Sprint_Default", 0, 2);
        sm.defaultState = loco;

        // Salto (blend tree 2D: idle al centro, 4 direcciones alrededor)
        BlendTree jumpTree;
        var jump = BT("Jump", 300, 250, out jumpTree);
        Add(jumpTree, "NoWep_Jump_From_Idle", 0, 0);
        Add(jumpTree, "NoWep_Jump_Start_Forward_Lfoot", 0, 1);
        Add(jumpTree, "NoWep_Jump_Start_Backward_Lfoot", 0, -1);
        Add(jumpTree, "NoWep_Jump_Start_Left_Lfoot", -1, 0);
        Add(jumpTree, "NoWep_Jump_Start_Right_Lfoot", 1, 0);

        // Agachado (Ctrl): pose agachada al centro + caminar agachado en 8 direcciones.
        // El PlayerController manda MoveX/MoveY con radio 1 = crouchSpeed.
        BlendTree crouchTree;
        var crouch = BT("Crouch", 40, 100, out crouchTree);
        Add(crouchTree, "Crouch_NoWep_CMM", 0, 0);
        Add(crouchTree, "Crouch_NoWeapon_N_NoAdditive", 0, 1);
        Add(crouchTree, "Crouch_NoWeapon_NE_NoAdditive", D, D);
        Add(crouchTree, "Crouch_NoWeapon_E_NoAdditive", 1, 0);
        Add(crouchTree, "Crouch_NoWeapon_SE_NoAdditive", D, -D);
        Add(crouchTree, "Crouch_NoWeapon_S_NoAdditive", 0, -1);
        Add(crouchTree, "Crouch_NoWeapon_SW_NoAdditive", -D, -D);
        Add(crouchTree, "Crouch_NoWeapon_W_NoAdditive", -1, 0);
        Add(crouchTree, "Crouch_NoWeapon_NW_NoAdditive", -D, D);
        bool hasCrouch = crouchTree.children.Length > 0;
        if (!hasCrouch) sm.RemoveState(crouch); // sin ningún clip de crouch no se crea el estado

        // Pico (usePickaxe): correr con el pico en las manos. Pose al centro, 8 direcciones y el sprint de siempre.
        BlendTree pickTree;
        var pickLoco = BT("PickLocomotion", 40, 250, out pickTree);
        AddPose(pickTree, "M_Melee_TwoHanded", 0, 0, 0.6f);
        Add(pickTree, "M_Jog_Melee_Twohanded_N_Core", 0, 1);
        Add(pickTree, "M_Jog_Melee_Twohanded_NE_Core", D, D);
        Add(pickTree, "M_Jog_Melee_Twohanded_E_Core", 1, 0);
        Add(pickTree, "M_Jog_Melee_Twohanded_SE_Core", D, -D);
        Add(pickTree, "M_Jog_Melee_Twohanded_S_Core", 0, -1);
        Add(pickTree, "M_Jog_Melee_Twohanded_SW_Core", -D, -D);
        Add(pickTree, "M_Jog_Melee_Twohanded_W_Core", -1, 0);
        Add(pickTree, "M_Jog_Melee_Twohanded_NW_Core", -D, D);
        Add(pickTree, "Sprint_Default", 0, 2);
        bool hasPickLoco = pickTree.children.Length >= 2;
        if (!hasPickLoco) sm.RemoveState(pickLoco);

        // Pico agachado: los lados usan el clip del pico (E y su espejo W, que es lo único que trae el pack);
        // adelante, atrás y diagonales reciclan el caminar agachado sin arma. Si falta ese clip, esa dirección usa la pose.
        BlendTree pickCrouchTree;
        var pickCrouch = BT("PickCrouch", 40, 400, out pickCrouchTree);
        var crouchE = Clip("Crouch_THMelee_E_Core");
        float pcLen = crouchE != null ? crouchE.averageDuration : 0.93f;
        const string pcPose = "Crouch_TwoHanded_Melee_CMM";
        void AddCrouchDir(string noWeaponClip, float x, float y)
        {
            if (Has(noWeaponClip)) Add(pickCrouchTree, noWeaponClip, x, y);
            else AddPose(pickCrouchTree, pcPose, x, y, pcLen);
        }
        AddPose(pickCrouchTree, pcPose, 0, 0, pcLen);
        AddCrouchDir("Crouch_NoWeapon_N_NoAdditive", 0, 1);     // N  (sin arma)
        AddCrouchDir("Crouch_NoWeapon_NE_NoAdditive", D, D);    // NE (sin arma)
        Add(pickCrouchTree, "Crouch_THMelee_E_Core", 1, 0);     // E  (con pico)
        AddCrouchDir("Crouch_NoWeapon_SE_NoAdditive", D, -D);   // SE (sin arma)
        AddCrouchDir("Crouch_NoWeapon_S_NoAdditive", 0, -1);    // S  (sin arma)
        AddCrouchDir("Crouch_NoWeapon_SW_NoAdditive", -D, -D);  // SW (sin arma)
        AddMirrored(pickCrouchTree, "Crouch_THMelee_E_Core", -1, 0); // W (espejo de E, con pico)
        AddCrouchDir("Crouch_NoWeapon_NW_NoAdditive", -D, D);   // NW (sin arma)
        bool hasPickCrouch = pickCrouchTree.children.Length > 0;
        if (!hasPickCrouch) sm.RemoveState(pickCrouch);

        var tacJump = StIn(sm, "TacJump_start", "TacJump_start", 600, -150);

        // Caída
        var jumpToFall = StIn(sm, "JumpToFalling", "JumpToFalling", 550, 250);
        var fall = StIn(sm, "Falling_loop", "Falling_loop", 800, 250);
        var fall2 = StIn(sm, "Fall_Lvl2", "NoWep_InAir_Fall_Loop_Lvl2", 1050, 250);
        var fall3 = StIn(sm, "Fall_Lvl3", "NoWep_InAir_Fall_Loop_Lvl3", 1300, 250);
        var tacFall = StIn(sm, "Tac_JumpFall", "Tac_JumpFall", 850, -150);
        var fallToSprint = StIn(sm, "Fall_to_TacticalSprint", "Fall_to_TacticalSprint", 1100, -150);

        // Vault y mantle
        var hurdle = StIn(sm, "Hurdle", "Hurdle_LandToSprint_100Fwd_50Up", 300, 450);
        var mantle = StIn(sm, "Mantle", "Hurdle_Mantle_LandToSprint_200Up_Mirrored", 300, 550);

        // ---- Transiciones de la capa base (el orden = prioridad) ----
        // Duraciones en segundos. Los "al terminar" y los mínimos se calculan con la duración real de cada clip.

        // Desde Locomotion
        // SprintAmount (0 = trote, 1 = sprint) sale de las velocidades del PlayerController, así no depende de un número fijo
        Link(loco, tacJump, -1, 0.08f, Is("Jump"), Is("IsSprinting"), Gt("SprintAmount", 0.5f)); // salto corriendo
        Link(loco, jump,    -1, 0.08f, Is("Jump"));
        Link(loco, hurdle,  -1, 0.12f, Is("Vault"));
        Link(loco, mantle,  -1, 0.12f, Is("Mantle"));
        Link(loco, fall,    -1, 0.15f, Not("IsGrounded")); // salir de un borde siempre usa la caída normal
        if (hasPickCrouch) Link(loco, pickCrouch, -1, 0.20f, Is("HasPickaxe"), Is("IsCrouching"));
        if (hasPickLoco)   Link(loco, pickLoco,   -1, 0.20f, Is("HasPickaxe"), Not("IsCrouching"));
        if (hasCrouch) Link(loco, crouch, -1, 0.20f, Is("IsCrouching"));

        // Agachado (el salto y la caída van primero: el orden es la prioridad)
        if (hasCrouch)
        {
            Link(crouch, jump, -1, 0.08f, Is("Jump"));
            Link(crouch, fall, -1, 0.15f, Not("IsGrounded"));
            if (hasPickCrouch) Link(crouch, pickCrouch, -1, 0.20f, Is("HasPickaxe"), Is("IsCrouching"));
            if (hasPickLoco)   Link(crouch, pickLoco,   -1, 0.20f, Is("HasPickaxe"), Not("IsCrouching"));
            Link(crouch, loco, -1, 0.20f, Not("IsCrouching"));
        }

        // Con el pico (el salto y la caída van primero)
        if (hasPickLoco)
        {
            Link(pickLoco, tacJump, -1, 0.08f, Is("Jump"), Is("IsSprinting"), Gt("SprintAmount", 0.5f));
            Link(pickLoco, jump,    -1, 0.08f, Is("Jump"));
            Link(pickLoco, fall,    -1, 0.15f, Not("IsGrounded"));
            if (hasPickCrouch) Link(pickLoco, pickCrouch, -1, 0.20f, Is("HasPickaxe"), Is("IsCrouching"));
            if (hasCrouch)     Link(pickLoco, crouch,     -1, 0.20f, Not("HasPickaxe"), Is("IsCrouching"));
            Link(pickLoco, loco, -1, 0.20f, Not("HasPickaxe"));
        }
        if (hasPickCrouch)
        {
            Link(pickCrouch, jump, -1, 0.08f, Is("Jump"));
            Link(pickCrouch, fall, -1, 0.15f, Not("IsGrounded"));
            if (hasPickLoco) Link(pickCrouch, pickLoco, -1, 0.20f, Is("HasPickaxe"), Not("IsCrouching"));
            if (hasCrouch)   Link(pickCrouch, crouch,   -1, 0.20f, Not("HasPickaxe"), Is("IsCrouching"));
            Link(pickCrouch, loco, -1, 0.20f, Not("HasPickaxe"), Not("IsCrouching"));
        }

        // Salto normal
        if (hasPickLoco) Link(jump, pickLoco, After(jump, 0.25f), 0.15f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(jump, loco,       After(jump, 0.25f),     0.15f, Is("IsGrounded")); // aterrizó antes de terminar el salto
        Link(jump, jumpToFall, End(jump, 0.15f),       0.15f);
        if (hasPickLoco) Link(jumpToFall, pickLoco, -1, 0.20f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(jumpToFall, loco, -1,                     0.20f, Is("IsGrounded"));
        Link(jumpToFall, fall, End(jumpToFall, 0.15f), 0.15f);

        // Caída
        if (hasPickLoco) Link(fall, pickLoco, -1, 0.20f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(fall, loco,   -1, 0.20f, Is("IsGrounded"));
        Link(fall, fall2,  -1, 0.25f, Gt("FallTime", 0.8f));
        if (hasPickLoco) Link(fall2, pickLoco, -1, 0.20f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(fall2, loco,  -1, 0.20f, Is("IsGrounded"));
        Link(fall2, fall3, -1, 0.25f, Gt("FallTime", 1.5f));
        if (hasPickLoco) Link(fall3, pickLoco, -1, 0.20f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(fall3, loco,  -1, 0.20f, Is("IsGrounded"));

        // Salto corriendo (solo se llega aquí saltando en sprint; nunca al caer de un borde)
        // Si aterrizas ANTES de que termine el clip (saltos cortos), igual se reproduce JogToTacSprint.
        // Va primero: en Unity el orden de las transiciones es su prioridad.
        Link(tacJump, fallToSprint, After(tacJump, 0.2f), 0.10f, Is("IsGrounded"), Is("IsSprinting"));
        if (hasPickLoco) Link(tacJump, pickLoco, After(tacJump, 0.25f), 0.15f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(tacJump, loco,    After(tacJump, 0.25f), 0.15f, Is("IsGrounded"));
        Link(tacJump, tacFall, End(tacJump, 0.15f),   0.15f);
        Link(tacFall, fallToSprint, -1, 0.10f, Is("IsGrounded"), Is("IsSprinting"));
        if (hasPickLoco) Link(tacFall, pickLoco, -1, 0.20f, Is("IsGrounded"), Is("HasPickaxe"));
        Link(tacFall, loco,         -1, 0.20f, Is("IsGrounded")); // si falta el clip o no sigues corriendo
        if (hasPickLoco) Link(fallToSprint, pickLoco, End(fallToSprint, 0.15f), 0.15f, Is("HasPickaxe"));
        Link(fallToSprint, loco, End(fallToSprint, 0.15f), 0.15f);

        // Vault y mantle terminan corriendo
        Link(hurdle, loco, End(hurdle, 0.20f), 0.20f);
        Link(mantle, loco, End(mantle, 0.20f), 0.20f);

        // =========================== CAPAS CON AVATAR MASK ===========================

        // Slide: cuerpo + piernas (los brazos del clip sostienen un arma, así que se enmascaran)
        var lowerMask = GetMask("SlideLowerBody",
            AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Body,
            AvatarMaskBodyPart.LeftLeg, AvatarMaskBodyPart.RightLeg,
            AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK);

        var lowerSm = NewLayer("SlideLower", lowerMask, AnimatorLayerBlendingMode.Override);
        var lEmpty = lowerSm.AddState("Empty", new Vector3(300, 0, 0));
        lowerSm.defaultState = lEmpty;
        var slideStart = StIn(lowerSm, "KneeSlideInitiate", "KneeSlideInitiate", 600, -60);
        var sliding = StIn(lowerSm, "KneeSliding", "KneeSliding", 600, 60);
        Link(lEmpty, slideStart, -1, 0.10f, Is("IsSliding"));
        Link(slideStart, lEmpty, -1, 0.15f, Not("IsSliding"));
        Link(slideStart, sliding, 0.9f, 0.10f);
        Link(sliding, lEmpty, -1, 0.20f, Not("IsSliding"));

        // Brazos en idle mientras te deslizas (sin arma en las manos)
        var armsMask = GetMask("SlideArms",
            AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers);

        var upperSm = NewLayer("SlideUpper", armsMask, AnimatorLayerBlendingMode.Override);
        var uEmpty = upperSm.AddState("Empty", new Vector3(300, 0, 0));
        upperSm.defaultState = uEmpty;
        var idleArms = StIn(upperSm, "IdleArms", "NoWep_Stand_Idle_Loop", 600, 0);
        Link(uEmpty, idleArms, -1, 0.15f, Is("IsSliding"));
        Link(idleArms, uEmpty, -1, 0.20f, Not("IsSliding"));

        // =========================== CAPAS DEL PICO Y DE LA CABEZA ===========================

        // Parte de arriba del cuerpo, sin piernas ni cabeza (la cabeza la manda HeadIdle)
        var upperBodyMask = GetMask("PickUpperBody",
            AvatarMaskBodyPart.Body,
            AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers);

        // PickCrouchHold: agachado con el pico, torso y brazos se quedan en la pose de sostener (como el idle agachado)
        // y solo las piernas siguen el caminar; así las manos no pierden el agarre del pico al moverte en ninguna dirección.
        var crouchHoldSm = NewLayer("PickCrouchHold", upperBodyMask, AnimatorLayerBlendingMode.Override);
        var crouchHoldPose = StIn(crouchHoldSm, "Hold", "Crouch_TwoHanded_Melee_CMM", 300, 0);
        if (crouchHoldPose != null) crouchHoldSm.defaultState = crouchHoldPose;

        // PickHold: sacar el pico y sostenerlo en el aire. El PlayerController le sube el peso solo cuando hace falta.
        var holdSm = NewLayer("PickHold", upperBodyMask, AnimatorLayerBlendingMode.Override);
        var holdPose = StIn(holdSm, "Hold", "M_Melee_TwoHanded", 300, 0);
        var equip = StIn(holdSm, "Equip", "Melee_WideGrip_Equip_CMM", 600, 0);
        if (holdPose != null) holdSm.defaultState = holdPose;
        Link(holdPose, equip, -1, 0.05f, Is("PickEquip"));
        Link(equip, holdPose, End(equip, 0.10f), 0.10f);

        // PickSwing: golpes 1 y 2 (de pie o agachado), con retorno y rebote. Solo mueve la parte de arriba: las piernas siguen con el correr.
        var swingSm = NewLayer("PickSwing", upperBodyMask, AnimatorLayerBlendingMode.Override);
        var swEmpty = swingSm.AddState("Empty", new Vector3(300, 0, 0));
        swingSm.defaultState = swEmpty;
        var sw1  = StIn(swingSm, "Swing1", "TwoHanded_Loop_Swing1_InMotion_120fps", 600, -150);
        var sw1c = StIn(swingSm, "Swing1Crouch", "TwoHanded_Loop_Swing1_InMotionCrouch_120fps", 600, -90);
        var sw1r = StInAny(swingSm, "Swing1Return", new[] { "TwoHanded_Loop_Swing1_2Idle_InMotion_120fps" }, 900, -150);
        var sw1rc = StInAny(swingSm, "Swing1ReturnCrouch",
            new[] { "TwoHanded_Loop_Swing1_2Idle_InMotionCrouch", "TwoHanded_Loop_Swing1_2Idle_InMotion_120fps" }, 900, -90);
        var sw2  = StIn(swingSm, "Swing2", "TwoHanded_Loop_Swing2_InMotion_120fps", 600, 90);
        var sw2c = StIn(swingSm, "Swing2Crouch", "TwoHanded_Loop_Swing2_InMotionCrouch_120fps", 600, 150);
        var sw2r = StIn(swingSm, "Swing2Return", "TwoHanded_Loop_Swing2_2Idle_InMotion_120fps", 900, 90);
        var sw2rc = StInAny(swingSm, "Swing2ReturnCrouch",
            new[] { "TwoHanded_Loop_Swing2_2Idle_InMotionCrouch", "TwoHanded_Loop_Swing2_2Idle_InMotion_120fps" }, 900, 150);
        var bounce1 = StIn(swingSm, "Bounce1", "TwoHanded_Loop_Swing1_Bounce", 1200, -120);
        var bounce2 = StIn(swingSm, "Bounce2", "TwoHanded_Loop_Swing2_Bounce", 1200, 120);

        // Desde reposo (agachado va primero; si falta su clip se usa el de pie)
        Link(swEmpty, sw1c, -1, 0.08f, Is("PickSwing1"), Is("IsCrouching"));
        Link(swEmpty, sw1,  -1, 0.08f, Is("PickSwing1"));
        Link(swEmpty, sw2c, -1, 0.08f, Is("PickSwing2"), Is("IsCrouching"));
        Link(swEmpty, sw2,  -1, 0.08f, Is("PickSwing2"));

        // Golpe 1: rebote si choca; si no, vuelve a la pose de sostener. Un clic a tiempo encadena el golpe 2 sin esperar.
        foreach (var s1 in new[] { sw1, sw1c })
        {
            Link(s1, bounce1, -1, 0.05f, Is("PickBounce"));
            Link(s1, (s1 == sw1c && sw1rc != null) ? sw1rc : sw1r, End(s1, 0.05f), 0.05f);
        }
        foreach (var r1 in new[] { sw1r, sw1rc })
        {
            Link(r1, sw2c, -1, 0.06f, Is("PickSwing2"), Is("IsCrouching"));
            Link(r1, sw2,  -1, 0.06f, Is("PickSwing2"));
            Link(r1, swEmpty, End(r1, 0.10f), 0.10f);
        }

        // Golpe 2 (igual, encadena con el golpe 1)
        foreach (var s2 in new[] { sw2, sw2c })
        {
            Link(s2, bounce2, -1, 0.05f, Is("PickBounce"));
            Link(s2, (s2 == sw2c && sw2rc != null) ? sw2rc : sw2r, End(s2, 0.05f), 0.05f);
        }
        foreach (var r2 in new[] { sw2r, sw2rc })
        {
            Link(r2, sw1c, -1, 0.06f, Is("PickSwing1"), Is("IsCrouching"));
            Link(r2, sw1,  -1, 0.06f, Is("PickSwing1"));
            Link(r2, swEmpty, End(r2, 0.10f), 0.10f);
        }
        Link(bounce1, swEmpty, End(bounce1, 0.10f), 0.10f);
        Link(bounce2, swEmpty, End(bounce2, 0.10f), 0.10f);

        // HeadIdle: la cabeza siempre con el movimiento del idle, así no se sacude al correr ni al girar
        var headMask = GetMask("HeadOnly", AvatarMaskBodyPart.Head);
        var headSm = NewLayer("HeadIdle", headMask, AnimatorLayerBlendingMode.Override);
        var headIdle = StIn(headSm, "Idle", "NoWep_Stand_Idle_Loop", 300, 0);
        if (headIdle != null) headSm.defaultState = headIdle;

        // PickHold empieza apagada: el PlayerController la sube al equipar y en el aire
        var layerList = ctrl.layers;
        foreach (var l in layerList)
            if (l.name == "PickHold" || l.name == "PickCrouchHold") l.defaultWeight = 0f;
        ctrl.layers = layerList;

        // =========================== CAPA ADITIVA DE ATERRIZAJE ===========================

        var landSm = NewLayer("Landing", null, AnimatorLayerBlendingMode.Additive);
        var landEmpty = landSm.AddState("Empty", new Vector3(300, 0, 0));
        landSm.defaultState = landEmpty;
        var land = StIn(landSm, "Land", "JumpLand_NoWep_CMM_Additive", 600, 0);
        var landMoving = StIn(landSm, "LandMoving", "JumpLandMoving_NoWep_CMM_Additive", 600, 90);
        // Si caes corriendo/moviéndote usa el aterrizaje en movimiento; si no, el de parado (va después: el orden es la prioridad)
        // El tiempo del clip lo manda el parámetro LandTime (así el aterrizaje puede empezar a mitad del clip).
        // La entrada es instantánea porque el PlayerController ya hace el fundido con el peso de la capa.
        foreach (var landState in new[] { land, landMoving })
        {
            if (landState == null) continue;
            landState.timeParameterActive = true;
            landState.timeParameter = "LandTime";
        }
        Link(landEmpty, landMoving, -1, 0.0f, Is("Land"), Gt("Speed", 2.5f));
        Link(landEmpty, land, -1, 0.0f, Is("Land"));
        Link(land, landEmpty, -1, 0.05f, Gt("LandTime", 0.97f));
        Link(landMoving, landEmpty, -1, 0.05f, Gt("LandTime", 0.97f));

        // IK Pass en la capa Base: lo necesita FootTurnIK para clavar los pies al girar estando quieto
        var allLayers = ctrl.layers;
        allLayers[0].iKPass = true;
        ctrl.layers = allLayers;

        // ---- Guardar ----
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = ctrl;
        EditorGUIUtility.PingObject(ctrl);

        string msg = "Animator creado en:\n" + path +
                     "\n\nArrástralo al Animator de Jonesy (o vuelve a correr el Scene Builder).";
        if (substituted.Count > 0)
        {
            var subs = new HashSet<string>(substituted);
            msg += "\n\nUsé un nombre parecido para:\n- " + string.Join("\n- ", subs);
        }
        if (missing.Count > 0)
        {
            var unique = new HashSet<string>(missing);
            msg += "\n\nNo encontré estos clips (se omitieron sus estados):\n- " + string.Join("\n- ", unique) +
                   "\n\nMira la Console: ahí están los nombres parecidos que hay en tu FBX.";
            foreach (var m in unique)
                Debug.LogWarning("[Animator Builder] No encontré '" + m + "'. Clips parecidos en el FBX:\n" +
                                 string.Join("\n", SimilarNames(clips, m)));
        }
        EditorUtility.DisplayDialog("Animator Builder", msg, "OK");
    }
}
