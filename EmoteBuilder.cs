using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class EmoteBuilder : EditorWindow
{
    [MenuItem("Tools/FanGame/Emote Builder")]
    static void Open()
    {
        GetWindow<EmoteBuilder>("Emote Builder");
    }

    class FacePreviewTarget
    {
        public Renderer renderer;
        public int propertyId;
        public int part;
        public MaterialPropertyBlock original;
    }

    EmoteLibrary library;
    GameObject player;
    GameObject fbx;
    string filter = "";

    List<AnimationClip> fbxClips;
    List<FacePreviewTarget> facePreviewTargets;
    MaterialPropertyBlock previewBlock;

    Vector2 clipScroll;
    Vector2 mainScroll;
    int selected = -1;
    float time;
    bool playing;
    double lastTick;
    FaceExpressionController previewFaceController;

    void OnEnable()
    {
        fbxClips = new List<AnimationClip>();
        facePreviewTargets = new List<FacePreviewTarget>();
        previewBlock = new MaterialPropertyBlock();

        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        UseSelection();
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        playing = false;
        RestoreFacePreview();

        if (AnimationMode.InAnimationMode())
            AnimationMode.StopAnimationMode();
    }

    static string Short(string n)
    {
        int i = n.LastIndexOf('|');
        return i >= 0 ? n.Substring(i + 1) : n;
    }

    void UseSelection()
    {
        GameObject go = Selection.activeGameObject;
        if (go != null && go.GetComponentInChildren<Animator>() != null)
        {
            RestoreFacePreview();
            player = go;
        }
    }

    Animator Anim()
    {
        return player != null
            ? player.GetComponentInChildren<Animator>()
            : null;
    }

    EmoteData Current()
    {
        if (library == null ||
            library.slots == null ||
            selected < 0 ||
            selected >= library.slots.Length)
            return null;

        return library.slots[selected];
    }

    void LoadFbxClips()
    {
        if (fbxClips == null)
            fbxClips = new List<AnimationClip>();

        fbxClips.Clear();

        if (fbx == null)
            return;

        string path = AssetDatabase.GetAssetPath(fbx);
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            AnimationClip clip = asset as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__"))
                fbxClips.Add(clip);
        }

        fbxClips.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Emotes"))
            AssetDatabase.CreateFolder("Assets", "Emotes");
    }

    void CreateLibrary()
    {
        EnsureFolder();

        EmoteLibrary newLibrary = CreateInstance<EmoteLibrary>();
        string path = AssetDatabase.GenerateUniqueAssetPath(
            "Assets/Emotes/EmoteLibrary.asset");

        AssetDatabase.CreateAsset(newLibrary, path);
        AssetDatabase.SaveAssets();
        library = newLibrary;
    }

    void AddClip(AnimationClip clip)
    {
        if (library == null || library.slots == null)
            return;

        int slot = System.Array.FindIndex(library.slots, item => item == null);
        if (slot < 0)
        {
            ShowNotification(new GUIContent("No hay casillas libres (son 16)"));
            return;
        }

        EnsureFolder();

        EmoteData emote = CreateInstance<EmoteData>();
        emote.clip = clip;
        emote.displayName = Short(clip.name).Replace('_', ' ');

        string path = AssetDatabase.GenerateUniqueAssetPath(
            "Assets/Emotes/" + Short(clip.name) + ".asset");

        AssetDatabase.CreateAsset(emote, path);
        library.slots[slot] = emote;
        selected = slot;
        time = 0f;

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
    }

    void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        float deltaTime = (float)(now - lastTick);
        lastTick = now;

        if (!playing)
            return;

        EmoteData emote = Current();
        if (emote == null || emote.clip == null)
        {
            StopPreview();
            return;
        }

        time += deltaTime;

        if (emote.loop && time >= emote.LoopEndTime)
            time = emote.loopStart;
        else if (time > emote.clip.length)
            time = 0f;

        Repaint();
    }

    void Sample(AnimationClip clip)
    {
        Animator animator = Anim();

        if (animator != null && clip != null)
        {
            if (!AnimationMode.InAnimationMode())
                AnimationMode.StartAnimationMode();

            AnimationMode.SampleAnimationClip(animator.gameObject, clip, time);
            SceneView.RepaintAll();
        }

        ApplyFacePreview(Current(), time);
    }

    void StopPreview()
    {
        playing = false;
        RestoreFacePreview();

        if (AnimationMode.InAnimationMode())
            AnimationMode.StopAnimationMode();
    }

    void CaptureFacePreview()
    {
        if (facePreviewTargets == null)
            facePreviewTargets = new List<FacePreviewTarget>();

        FaceExpressionController controller = player != null
            ? player.GetComponentInChildren<FaceExpressionController>(true)
            : null;

        if (controller != previewFaceController)
        {
            RestoreFacePreview();
            previewFaceController = controller;
        }

        if (controller == null || facePreviewTargets.Count > 0)
            return;

        AddFacePreviewTarget(controller.leftEyeRenderer,
            controller.leftEyeTextureProperty, 0);
        AddFacePreviewTarget(controller.rightEyeRenderer,
            controller.rightEyeTextureProperty, 1);
        AddFacePreviewTarget(controller.mouthRenderer,
            controller.mouthTextureProperty, 2);
    }

    void AddFacePreviewTarget(
        Renderer targetRenderer,
        string propertyName,
        int part)
    {
        if (targetRenderer == null || string.IsNullOrEmpty(propertyName))
            return;

        FacePreviewTarget target = new FacePreviewTarget
        {
            renderer = targetRenderer,
            propertyId = Shader.PropertyToID(propertyName),
            part = part,
            original = new MaterialPropertyBlock()
        };

        target.renderer.GetPropertyBlock(target.original);
        facePreviewTargets.Add(target);
    }

    void RestoreFacePreview()
    {
        if (facePreviewTargets != null)
        {
            foreach (FacePreviewTarget target in facePreviewTargets)
            {
                if (target != null &&
                    target.renderer != null &&
                    target.original != null)
                {
                    target.renderer.SetPropertyBlock(target.original);
                }
            }

            facePreviewTargets.Clear();
        }

        previewFaceController = null;
    }

    void ApplyFacePreview(EmoteData emote, float previewTime)
    {
        CaptureFacePreview();

        if (previewFaceController == null)
            return;

        if (previewBlock == null)
            previewBlock = new MaterialPropertyBlock();

        foreach (FacePreviewTarget target in facePreviewTargets)
        {
            if (target == null || target.renderer == null)
                continue;

            target.renderer.SetPropertyBlock(target.original);

            Texture texture = LatestCueTexture(
                emote, previewTime, target.part);

            if (texture == null)
                continue;

            Material material = target.renderer.sharedMaterial;
            if (material == null ||
                !material.HasProperty(target.propertyId))
            {
                continue;
            }

            target.renderer.GetPropertyBlock(previewBlock);
            previewBlock.SetTexture(target.propertyId, texture);
            target.renderer.SetPropertyBlock(previewBlock);
        }

        SceneView.RepaintAll();
    }

    static Texture LatestCueTexture(
        EmoteData emote,
        float previewTime,
        int part)
    {
        if (emote == null || emote.faceCues == null)
            return null;

        Texture result = null;
        float latestTime = float.NegativeInfinity;

        foreach (EmoteFaceCue cue in emote.faceCues)
        {
            if (cue == null ||
                cue.time > previewTime ||
                cue.time < latestTime)
            {
                continue;
            }

            Texture candidate;
            if (part == 0)
                candidate = cue.leftEye != null ? cue.leftEye : cue.eyes;
            else if (part == 1)
                candidate = cue.rightEye != null ? cue.rightEye : cue.eyes;
            else
                candidate = cue.mouth;

            if (candidate == null)
                continue;

            result = candidate;
            latestTime = cue.time;
        }

        return result;
    }

    bool DrawFaceCues(EmoteData emote, float clipLength)
    {
        bool changed = false;
        float maxTime = Mathf.Max(0.01f, clipLength);

        CaptureFacePreview();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(
            "Expresiones faciales",
            EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Asigna los Renderer de los planos en FaceExpressionController. " +
            "Aquí eliges las texturas y el tiempo del cambio. " +
            "Los nombres de propiedad como _MainTex o _BaseMap son propiedades " +
            "de textura del shader, no nombres de materiales.",
            MessageType.Info);

        if (previewFaceController == null)
        {
            EditorGUILayout.HelpBox(
                "No se encontró FaceExpressionController en el jugador. " +
                "Los cambios se guardarán, pero no se podrán previsualizar.",
                MessageType.Warning);
        }

        if (emote.faceCues == null)
        {
            emote.faceCues = new EmoteFaceCue[0];
            changed = true;
        }

        for (int i = 0; i < emote.faceCues.Length; i++)
        {
            EmoteFaceCue cue = emote.faceCues[i];

            if (cue == null)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(
                    "Cambio facial " + (i + 1) + " sin configurar");

                if (GUILayout.Button("Crear", GUILayout.Width(60)))
                {
                    emote.faceCues[i] = new EmoteFaceCue
                    {
                        time = Mathf.Clamp(time, 0f, clipLength)
                    };
                    changed = true;
                }

                EditorGUILayout.EndHorizontal();
                continue;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                "Cambio facial " + (i + 1),
                EditorStyles.boldLabel);

            if (GUILayout.Button("Quitar", GUILayout.Width(60)))
            {
                EmoteFaceCue[] cues =
                    new EmoteFaceCue[emote.faceCues.Length - 1];

                if (i > 0)
                    System.Array.Copy(emote.faceCues, 0, cues, 0, i);

                if (i < emote.faceCues.Length - 1)
                {
                    System.Array.Copy(
                        emote.faceCues,
                        i + 1,
                        cues,
                        i,
                        emote.faceCues.Length - i - 1);
                }

                emote.faceCues = cues;
                changed = true;

                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();

                i--;
                continue;
            }

            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();

            cue.time = EditorGUILayout.Slider(
                "Tiempo (s)", cue.time, 0f, maxTime);

            cue.eyes = (Texture)EditorGUILayout.ObjectField(
                "Ambos ojos", cue.eyes, typeof(Texture), false);

            cue.leftEye = (Texture)EditorGUILayout.ObjectField(
                "Ojo izquierdo", cue.leftEye, typeof(Texture), false);

            cue.rightEye = (Texture)EditorGUILayout.ObjectField(
                "Ojo derecho", cue.rightEye, typeof(Texture), false);

            cue.mouth = (Texture)EditorGUILayout.ObjectField(
                "Boca", cue.mouth, typeof(Texture), false);

            if (EditorGUI.EndChangeCheck())
                changed = true;

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Añadir cambio facial"))
        {
            int oldLength = emote.faceCues.Length;
            System.Array.Resize(ref emote.faceCues, oldLength + 1);

            emote.faceCues[oldLength] = new EmoteFaceCue
            {
                time = Mathf.Clamp(time, 0f, clipLength)
            };

            changed = true;
        }

        return changed;
    }

    void OnGUI()
    {
        if (fbxClips == null)
            fbxClips = new List<AnimationClip>();

        if (facePreviewTargets == null)
            facePreviewTargets = new List<FacePreviewTarget>();

        if (previewBlock == null)
            previewBlock = new MaterialPropertyBlock();

        mainScroll = EditorGUILayout.BeginScrollView(
            mainScroll, false, true);

        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();

        library = (EmoteLibrary)EditorGUILayout.ObjectField(
            "Biblioteca", library, typeof(EmoteLibrary), false);

        if (GUILayout.Button("Crear", GUILayout.Width(60)))
            CreateLibrary();

        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();

        EditorGUI.BeginChangeCheck();

        player = (GameObject)EditorGUILayout.ObjectField(
            "Jugador (con Animator)",
            player,
            typeof(GameObject),
            true);

        bool playerChanged = EditorGUI.EndChangeCheck();

        if (playerChanged)
            RestoreFacePreview();

        if (GUILayout.Button("Usar selección", GUILayout.Width(100)))
            UseSelection();

        EditorGUILayout.EndHorizontal();

        if (library == null)
        {
            EditorGUILayout.HelpBox(
                "Crea una biblioteca o arrastra una existente.",
                MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        if (library.slots == null ||
            library.slots.Length != EmoteLibrary.SlotCount)
        {
            System.Array.Resize(
                ref library.slots,
                EmoteLibrary.SlotCount);
        }

        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();

        fbx = (GameObject)EditorGUILayout.ObjectField(
            "FBX con los clips", fbx, typeof(GameObject), false);

        if (EditorGUI.EndChangeCheck())
            LoadFbxClips();

        filter = EditorGUILayout.TextField("Filtrar", filter);

        clipScroll = EditorGUILayout.BeginScrollView(
            clipScroll, GUILayout.Height(110));

        foreach (AnimationClip clip in fbxClips)
        {
            string clipName = Short(clip.name);

            if (filter.Length > 0 &&
                clipName.ToLowerInvariant().IndexOf(
                    filter.ToLowerInvariant()) < 0)
            {
                continue;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(clipName);

            if (GUILayout.Button("Añadir", GUILayout.Width(60)))
                AddClip(clip);

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(
            "Casillas (1 = arriba, en sentido del reloj)",
            EditorStyles.boldLabel);

        for (int i = 0; i < library.slots.Length; i++)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label((i + 1).ToString(), GUILayout.Width(18));

            EditorGUI.BeginChangeCheck();

            library.slots[i] = (EmoteData)EditorGUILayout.ObjectField(
                library.slots[i], typeof(EmoteData), false);

            if (EditorGUI.EndChangeCheck())
                EditorUtility.SetDirty(library);

            GUI.backgroundColor = i == selected
                ? new Color(0.6f, 0.85f, 1f)
                : Color.white;

            if (GUILayout.Button("Editar", GUILayout.Width(55)))
            {
                selected = i;
                time = 0f;
                playing = false;
            }

            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();
        }

        EmoteData emote = Current();

        if (emote != null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(
                "Emote " + (selected + 1),
                EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            emote.displayName = EditorGUILayout.TextField(
                "Nombre", emote.displayName);

            emote.icon = (Sprite)EditorGUILayout.ObjectField(
                "Icono", emote.icon, typeof(Sprite), false);

            emote.clip = (AnimationClip)EditorGUILayout.ObjectField(
                "Clip", emote.clip, typeof(AnimationClip), false);

            emote.sound = (AudioClip)EditorGUILayout.ObjectField(
                "Sonido", emote.sound, typeof(AudioClip), false);

            emote.walkable = EditorGUILayout.Toggle(
                "Permitir caminar durante el emote",
                emote.walkable);

            if (emote.walkable)
            {
                emote.walkSpeedMultiplier = EditorGUILayout.Slider(
                    "Velocidad caminando",
                    emote.walkSpeedMultiplier,
                    0.05f,
                    1f);

                emote.movementCancelDistance = EditorGUILayout.Slider(
                    "Distancia máxima antes de cancelar (m)",
                    emote.movementCancelDistance,
                    0.1f,
                    10f);

                emote.cancelOnBackward = EditorGUILayout.Toggle(
                    "Cancelar si camina hacia atrás",
                    emote.cancelOnBackward);

                emote.cancelOnSharpDirectionChange =
                    EditorGUILayout.Toggle(
                        "Cancelar cambio brusco de dirección",
                        emote.cancelOnSharpDirectionChange);

                if (emote.cancelOnSharpDirectionChange)
                {
                    emote.sharpDirectionChangeAngle =
                        EditorGUILayout.Slider(
                            "Ángulo brusco (grados)",
                            emote.sharpDirectionChangeAngle,
                            30f,
                            180f);

                    emote.directionChangeInputThreshold =
                        EditorGUILayout.Slider(
                            "Input mínimo para detectar cambio",
                            emote.directionChangeInputThreshold,
                            0.1f,
                            1f);
                }
            }

            emote.loop = EditorGUILayout.Toggle(
                "Hace loop", emote.loop);

            if (EditorGUI.EndChangeCheck())
                EditorUtility.SetDirty(emote);

            float clipLength = emote.clip != null
                ? emote.clip.length
                : 0f;

            if (DrawFaceCues(emote, clipLength))
                EditorUtility.SetDirty(emote);

            if (emote.clip != null)
            {
                time = Mathf.Clamp(
                    EditorGUILayout.Slider(
                        "Tiempo (s)", time, 0f, clipLength),
                    0f,
                    clipLength);

                if (GUILayout.Button(
                    playing ? "Pausar" : "Reproducir vista previa"))
                {
                    playing = !playing;
                }

                if (emote.loop)
                {
                    EditorGUI.BeginChangeCheck();

                    emote.loopStart = EditorGUILayout.Slider(
                        "Loop empieza (s)",
                        emote.loopStart,
                        0f,
                        clipLength);

                    emote.loopEnd = EditorGUILayout.Slider(
                        "Loop termina (s, 0 = final)",
                        emote.loopEnd,
                        0f,
                        clipLength);

                    EditorGUILayout.BeginHorizontal();

                    if (GUILayout.Button("Inicio = tiempo actual"))
                        emote.loopStart = time;

                    if (GUILayout.Button("Fin = tiempo actual"))
                        emote.loopEnd = time;

                    EditorGUILayout.EndHorizontal();

                    if (EditorGUI.EndChangeCheck())
                        EditorUtility.SetDirty(emote);
                }

                if (Anim() != null)
                {
                    Sample(emote.clip);
                }
                else
                {
                    ApplyFacePreview(emote, time);
                    EditorGUILayout.HelpBox(
                        "Elige un jugador con Animator para ver la animación. " +
                        "Las expresiones faciales se previsualizan si el jugador " +
                        "tiene FaceExpressionController.",
                        MessageType.None);
                }
            }
            else
            {
                ApplyFacePreview(emote, time);
            }
        }

        EditorGUILayout.Space();

        if (GUILayout.Button(
            "Aplicar al Animator del jugador",
            GUILayout.Height(30)))
        {
            Apply();
        }

        EditorGUILayout.EndScrollView();
    }

    void Apply()
    {
        StopPreview();

        Animator animator = Anim();
        AnimatorController controller = animator != null
            ? animator.runtimeAnimatorController as AnimatorController
            : null;

        if (controller == null)
        {
            ShowNotification(
                new GUIContent(
                    "El jugador no tiene un AnimatorController válido"));
            return;
        }

        bool hasEmotingParameter = false;

        foreach (AnimatorControllerParameter parameter
                 in controller.parameters)
        {
            if (parameter.name == "Emoting")
                hasEmotingParameter = true;
        }

        if (!hasEmotingParameter)
        {
            controller.AddParameter(
                "Emoting",
                AnimatorControllerParameterType.Bool);
        }

        for (int i = controller.layers.Length - 1; i >= 0; i--)
        {
            if (controller.layers[i].name == "Emote")
                controller.RemoveLayer(i);
        }

        controller.AddLayer("Emote");

        AnimatorControllerLayer[] layers = controller.layers;
        AnimatorControllerLayer layer = layers[layers.Length - 1];
        layer.defaultWeight = 1f;
        layer.blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;

        AnimatorStateMachine stateMachine =
            controller.layers[controller.layers.Length - 1].stateMachine;

        AnimatorState empty = stateMachine.AddState(
            "Empty", new Vector3(300, 0, 0));

        stateMachine.defaultState = empty;

        int count = 0;

        for (int i = 0; i < library.slots.Length; i++)
        {
            EmoteData data = library.slots[i];
            if (data == null || data.clip == null)
                continue;

            AnimatorState state = stateMachine.AddState(
                "Emote" + i,
                new Vector3(600, i * 60 - 200, 0));

            state.motion = data.clip;

            AnimatorStateTransition back = state.AddTransition(empty);
            back.hasExitTime = false;
            back.hasFixedDuration = true;
            back.duration = 0.25f;
            back.AddCondition(
                AnimatorConditionMode.IfNot,
                0f,
                "Emoting");

            count++;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        ShowNotification(
            new GUIContent("Capa Emote lista: " + count + " emotes"));
    }
}
