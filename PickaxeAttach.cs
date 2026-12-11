// PickaxeAttach.cs  ->  Assets/Scripts/PickaxeAttach.cs
// Crea el modelo del pico y lo une a un hueso del jugador cuando PlayerController.usePickaxe está activado.
// Al desactivarlo, el pico se oculta.
//
// FIX: si el esqueleto salió de Blender con escala distinta de 1, el hueso de la mano tiene una escala
// acumulada en el mundo (lossyScale) y el pico, al ser hijo del hueso, la heredaba (se veía enorme o diminuto).
// Ahora se compensa esa escala para que el pico siempre mida lo mismo que su prefab.

using System.Text;
using UnityEngine;

public class PickaxeAttach : MonoBehaviour
{
    [Header("Referencias (se buscan solas si están vacías)")]
    public PlayerController player;
    public Animator animator;

    [Header("Modelo")]
    public GameObject pickaxePrefab;

    [Header("Hueso del jugador donde se agarra")]
    public HumanBodyBones bone = HumanBodyBones.RightHand;
    public string boneNameOverride = "";

    [Header("Punto de agarre del pico")]
    public string gripSocketName = "Melee_TwoHanded_HandleSocket";
    public bool alignGripToBone = true;

    [Header("Ajuste fino respecto al hueso")]
    [Tooltip("Con 'Compensate Bone Scale' activado, este valor está en metros del mundo.")]
    public Vector3 offsetPosition = Vector3.zero;
    public Vector3 offsetEuler = Vector3.zero;
    [Tooltip("Escala final del pico en el mundo (1 = tamaño del prefab).")]
    public Vector3 localScale = Vector3.one;

    [Header("Escala del hueso (rigs escalados en Blender)")]
    [Tooltip("Cancela la escala acumulada del hueso para que el pico mida lo mismo en cualquier rig.")]
    public bool compensateBoneScale = true;

    [Header("Aparición")]
    public float showDelay = 0.15f;

    GameObject instance;
    Transform hand, grip;
    float activeTime;

    void Awake()
    {
        if (player == null) player = GetComponent<PlayerController>();
        if (animator == null && player != null) animator = player.animator;
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void Start()
    {
        if (pickaxePrefab == null)
        {
            Debug.LogWarning("[PickaxeAttach] Falta el 'Pickaxe Prefab'.", this);
            return;
        }

        hand = FindPlayerBone();
        if (hand == null) return;

        Vector3 hs = hand.lossyScale;
        bool scaleIsOne = Mathf.Abs(hs.x - 1f) < 0.01f && Mathf.Abs(hs.y - 1f) < 0.01f && Mathf.Abs(hs.z - 1f) < 0.01f;
        if (!scaleIsOne)
        {
            Debug.LogWarning("[PickaxeAttach] El hueso '" + hand.name + "' tiene escala en el mundo " + hs +
                             (compensateBoneScale
                                 ? ". Se compensa automáticamente. Para arreglarlo de raíz, aplica la escala del armature en Blender y reexporta."
                                 : ". 'Compensate Bone Scale' está desactivado: el pico heredará esa escala."), this);
        }

        instance = Instantiate(pickaxePrefab, hand);
        instance.name = pickaxePrefab.name + " (en mano)";

        grip = FindDeep(instance.transform, gripSocketName);
        if (alignGripToBone && grip == null)
            Debug.LogWarning("[PickaxeAttach] No encontré el punto '" + gripSocketName + "' en el pico.", this);

        foreach (var col in instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
        foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
        }

        instance.SetActive(false);
    }

    void LateUpdate()
    {
        if (instance == null) return;

        bool active = player != null &&
                      player.usePickaxe &&
                      !player.IsSprintingRunning &&
                      !player.Emoting;

        activeTime = active ? activeTime + Time.deltaTime : 0f;
        bool visible = active && activeTime >= showDelay;

        if (instance.activeSelf != visible) instance.SetActive(visible);
        if (visible) ApplyPose();
    }

    void ApplyPose()
    {
        Transform root = instance.transform;

        // Factor que cancela la escala acumulada del hueso (1,1,1 si el rig ya está en escala 1).
        Vector3 comp = Vector3.one;
        if (compensateBoneScale)
        {
            Vector3 hs = hand.lossyScale;
            comp = new Vector3(
                Mathf.Abs(hs.x) > 0.0001f ? 1f / hs.x : 1f,
                Mathf.Abs(hs.y) > 0.0001f ? 1f / hs.y : 1f,
                Mathf.Abs(hs.z) > 0.0001f ? 1f / hs.z : 1f);
        }

        root.localScale = Vector3.Scale(localScale, comp);
        root.localRotation = Quaternion.identity;
        root.localPosition = Vector3.zero;

        Quaternion offRot = Quaternion.Euler(offsetEuler);
        Vector3 offPos = Vector3.Scale(offsetPosition, comp);

        if (alignGripToBone && grip != null)
        {
            // gripPos se calcula con el pico ya escalado y sin rotar, en el espacio local del hueso.
            Vector3 gripPos = hand.InverseTransformPoint(grip.position);
            Quaternion gripRot = Quaternion.Inverse(hand.rotation) * grip.rotation;
            Quaternion q = offRot * Quaternion.Inverse(gripRot);
            root.localRotation = q;
            root.localPosition = offPos - q * gripPos;
        }
        else
        {
            root.localRotation = offRot;
            root.localPosition = offPos;
        }
    }

    Transform FindPlayerBone()
    {
        if (animator == null)
        {
            Debug.LogWarning("[PickaxeAttach] No encuentro el Animator del jugador.", this);
            return null;
        }

        if (!string.IsNullOrEmpty(boneNameOverride))
        {
            Transform t = FindDeep(animator.transform, boneNameOverride);
            if (t == null)
                Debug.LogWarning("[PickaxeAttach] No encontré ningún hueso llamado '" + boneNameOverride + "'.", this);
            return t;
        }

        if (!animator.isHuman)
        {
            Debug.LogWarning("[PickaxeAttach] El rig no es Humanoid: escribe el nombre del hueso en 'Bone Name Override'.", this);
            return null;
        }

        Transform b = animator.GetBoneTransform(bone);
        if (b == null) Debug.LogWarning("[PickaxeAttach] El Avatar no tiene asignado el hueso " + bone + ".", this);
        return b;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root == null || string.IsNullOrEmpty(name)) return null;

        Transform partial = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase)) return t;
            if (partial == null && t.name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) partial = t;
        }
        return partial;
    }

    [ContextMenu("Imprimir huesos del jugador")]
    void PrintPlayerBones()
    {
        Dump(animator != null ? animator.transform : transform, "Huesos del jugador");
    }

    [ContextMenu("Imprimir huesos del pico")]
    void PrintPickaxeBones()
    {
        if (instance == null) { Debug.Log("[PickaxeAttach] Dale a Play primero: el pico se crea al empezar.", this); return; }
        Dump(instance.transform, "Huesos del pico");
    }

    static void Dump(Transform root, string title)
    {
        var sb = new StringBuilder(title + ":\n");
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) sb.AppendLine(t.name);
        Debug.Log(sb.ToString());
    }
}
