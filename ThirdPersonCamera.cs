// ThirdPersonCamera.cs  ->  Assets/Scripts/ThirdPersonCamera.cs
// Cámara orbital con colisión contra paredes. Durante el emote la cámara funciona normalmente.
// Mantener clic derecho permite un vistazo temporal fuera del límite vertical normal; al soltarlo
// vuelve a la orientación exacta previa al clic, sin aplicar el delta residual del mouse.

using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Objetivo (el Scene Builder lo asigna solo)")]
    public Transform target;

    [Header("Posición")]
    [Tooltip("Altura del punto que mira la cámara, medida desde los pies del personaje")]
    public float heightOffset = 1.6f;
    public float distance = 3.5f;
    [Tooltip("Desplazamiento lateral. Positivo = sobre el hombro derecho")]
    public float shoulderOffset = 0.6f;

    [Header("Control")]
    public float sensitivity = 2f;
    public float minPitch = -30f;
    public float maxPitch = 70f;
    [Range(0f, 89f), Tooltip("Límite hacia abajo (mirar desde arriba) ampliado mientras se mantiene clic derecho durante un emote")]
    public float emoteAimPitchLimit = 85f;
    [Range(-89f, 0f), Tooltip("Límite hacia arriba (cámara por debajo del personaje) con clic derecho en un emote. Más negativo = la cámara se mete bajo el suelo y dentro del personaje")]
    public float emoteAimMinPitch = -45f;

    [Header("Efecto al correr")]
    public float sprintFovKick = 10f;
    public float sprintDistanceBonus = 0.5f;
    public float effectSmoothing = 6f;

    [Header("Aterrizaje")]
    public float landDipAmount = 0.25f;

    [Header("Agacharse")]
    public float crouchDropAmount = 0.5f;

    [Header("Colisión")]
    public float collisionRadius = 0.25f;
    public LayerMask collisionMask = ~(1 << 2);

    float yaw;
    float pitch;
    bool locked;
    bool emoteAimActive;
    float emoteAimReturnYaw;
    float emoteAimReturnPitch;

    /// <summary>true mientras hay un menú abierto (rueda de emotes): la cámara no gira con el mouse</summary>
    public static bool InputBlocked;

    Camera cam;
    PlayerController player;
    EmotePlayer emotePlayer;
    float baseFov;
    float sprintBlend;
    float dipSmoothed;

    void Start()
    {
        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        pitch = e.x > 180f ? e.x - 360f : e.x;

        cam = GetComponent<Camera>();
        if (cam != null) baseFov = cam.fieldOfView;
        if (target != null)
        {
            player = target.GetComponentInParent<PlayerController>();
            if (player == null) player = target.GetComponentInChildren<PlayerController>();
            emotePlayer = target.GetComponentInParent<EmotePlayer>();
            if (emotePlayer == null) emotePlayer = target.GetComponentInChildren<EmotePlayer>();
        }

        SetCursorLocked(true);
    }

    static float Exp25(float dt) { return Mathf.Exp(-25f * dt); }

    void SetCursorLocked(bool value)
    {
        locked = value;
        Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !value;
    }

    void LateUpdate()
    {
        if (GameInput.EscapePressed) SetCursorLocked(false);
        else if (!locked && GameInput.ClickPressed) SetCursorLocked(true);

        if (target == null) return;

        bool emoteActive = emotePlayer != null && emotePlayer.IsPlaying;
        bool emoteAimHeld = emoteActive && GameInput.AimHeld && locked && !InputBlocked;
        bool skipLookThisFrame = false;

        if (emoteAimActive && !emoteAimHeld)
        {
            // Vuelve al ángulo guardado. No consumimos Look en este frame para no aplicar
            // el delta que quedó acumulado al soltar RMB.
            yaw = emoteAimReturnYaw;
            pitch = emoteAimReturnPitch;
            emoteAimActive = false;
            skipLookThisFrame = true;
        }
        else if (emoteAimHeld && !emoteAimActive)
        {
            // Captura la orientación actual en el flanco de pulsación; descarta el delta de ese frame.
            emoteAimActive = true;
            emoteAimReturnYaw = yaw;
            emoteAimReturnPitch = pitch;
            skipLookThisFrame = true;
        }

        // Cámara normal sigue activa siempre, incluso durante el emote.
        // En RMB durante el emote se expande verticalmente el rango; horizontalmente ya es 360 grados.
        if (locked && !InputBlocked && !skipLookThisFrame)
        {
            Vector2 look = GameInput.Look;
            yaw += look.x * sensitivity;
            pitch -= look.y * sensitivity;

            if (emoteAimHeld)
                pitch = Mathf.Clamp(pitch, emoteAimMinPitch, emoteAimPitchLimit);
            else
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }
        else if ((!locked || InputBlocked) && emoteAimActive)
        {
            yaw = emoteAimReturnYaw;
            pitch = emoteAimReturnPitch;
            emoteAimActive = false;
        }

        float amount = player != null ? player.SprintAmount : 0f;
        sprintBlend = Mathf.Lerp(sprintBlend, amount, 1f - Mathf.Exp(-effectSmoothing * Time.deltaTime));
        if (cam != null) cam.fieldOfView = baseFov + sprintFovKick * sprintBlend;
        float dist = distance + sprintDistanceBonus * sprintBlend;

        float dip = player != null ? player.LandDip : 0f;
        dipSmoothed = Mathf.Lerp(dipSmoothed, dip, 1f - Exp25(Time.deltaTime));
        float crouch = player != null ? player.CrouchAmount : 0f;

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * (heightOffset - landDipAmount * dipSmoothed - crouchDropAmount * crouch) + rot * Vector3.right * shoulderOffset;
        Vector3 desired = pivot - rot * Vector3.forward * dist;

        Vector3 dir = desired - pivot;
        float len = dir.magnitude;
        if (len > 0.001f)
        {
            dir /= len;
            RaycastHit hit;
            if (Physics.SphereCast(pivot, collisionRadius, dir, out hit, len, collisionMask, QueryTriggerInteraction.Ignore))
                desired = pivot + dir * Mathf.Max(hit.distance, 0.3f);
        }

        transform.SetPositionAndRotation(desired, rot);
    }
}
