// FootIK.cs  ->  Assets/Scripts/FootIK.cs
// Pega los pies al suelo en rampas y escalones (IK de pies para un Animator Humanoid).
//
// - PlayerController lo añade solo al objeto del Animator (OnAnimatorIK solo funciona ahí).
// - Necesita "IK Pass" activado en la capa BASE del Animator. El Animator Builder ya lo activa;
//   si usas un controller viejo: Animator > Layers > engranaje de "Base Layer" > IK Pass.
// - Solo cambia la ALTURA de cada pie respetando el paso de la animación: si el pie va en el aire
//   sigue en el aire, lo único que cambia es a qué altura apoya.
// - Baja un poco la cadera cuando un pie queda más bajo (así la pierna llega al suelo).
// - Se apaga solo en el aire y en el slide.
// - Los límites (cuánto sube/baja un pie, cuánto baja la cadera, cuánto se estira o se dobla la pierna, cuánto se
//   inclina el pie) se calculan con el largo de pierna REAL del modelo, así un modelo más bajo (por ejemplo femenino)
//   no se estira ni atraviesa el cuerpo.
// - Esto NO arregla los saltos de estado del Animator (eso lo hace el "suelo pegajoso" del PlayerController);
//   solo mejora cómo se ven los pies.

using UnityEngine;

[RequireComponent(typeof(Animator))]
public class FootIK : MonoBehaviour
{
    [Range(0f, 1f), Tooltip("Fuerza general del IK (0 = apagado)")]
    public float weight = 1f;

    [Tooltip("Por defecto ignora la capa 'Ignore Raycast', donde queda el jugador")]
    public LayerMask groundMask = ~(1 << 2);

    [Header("Rayos")]
    [Tooltip("Altura sobre el tobillo desde donde sale el rayo hacia abajo")]
    public float rayStartHeight = 0.6f;
    [Tooltip("Largo del rayo (debe ser mayor que Ray Start Height + Max Step Down)")]
    public float rayLength = 1.4f;

    [Header("Límites")]
    [Tooltip("Metros máximos que se sube un pie respecto al plano del personaje")]
    public float maxStepUp = 0.4f;
    [Tooltip("Metros máximos que se baja un pie respecto al plano del personaje")]
    public float maxStepDown = 0.4f;
    [Tooltip("Pendiente máxima (grados) donde se pega el pie; más inclinado se ignora")]
    public float maxSlopeAngle = 35f;

    [Header("Límites según la pierna del modelo")]
    [Tooltip("Cuánto puede subir o bajar un pie, como fracción del largo de la pierna (muslo + pantorrilla). " +
             "Un modelo más bajo o con piernas más cortas tiene límites más cortos solo. Se usa el menor entre esto y Max Step Up/Down")]
    [Range(0.05f, 0.6f)] public float stepFraction = 0.3f;
    [Tooltip("Cuánto puede bajar la cadera como fracción del largo de la pierna")]
    [Range(0f, 0.5f)] public float maxBodyDropFraction = 0.2f;
    [Tooltip("Qué tan estirada puede quedar la pierna (1 = recta del todo). Nunca limita más que la propia animación, " +
             "solo corta lo que el IK pida de más")]
    [Range(0.8f, 1f)] public float maxLegExtension = 0.98f;
    [Tooltip("Qué tan doblada puede quedar la pierna (distancia cadera-tobillo como fracción del largo de la pierna). " +
             "Evita que el pie suba hasta atravesar el cuerpo")]
    [Range(0.1f, 0.8f)] public float minLegFold = 0.3f;
    [Tooltip("Inclinación máxima del pie en grados (evita pies torcidos en rampas o aristas)")]
    [Range(0f, 60f)] public float maxFootTilt = 30f;
    [Tooltip("Cuánto puede comprimirse la pierna respecto a como ya la tenía la animación (0.15 = como máximo 15% más corta). " +
             "Es lo que evita que el pie suba y atraviese el cuerpo, sobre todo agachado")]
    [Range(0.02f, 0.5f)] public float maxLegCompress = 0.15f;

    [Header("Agachado y giros")]
    [Range(0f, 1f), Tooltip("Cuánto se reducen los límites del IK al agacharse (0 = sin IK agachado, 1 = igual que de pie)")]
    public float crouchLimitScale = 0.35f;
    [Tooltip("Velocidad máxima (m/s) con la que un pie puede subir o bajar por el IK. Evita saltos al girar sobre una rampa")]
    public float maxOffsetSpeed = 1.2f;
    [Tooltip("Giro (grados por segundo) desde el que el IK empieza a bajar su fuerza")]
    public float turnFadeStart = 120f;
    [Tooltip("Giro (grados por segundo) en el que el IK llega a su mínimo (30% de fuerza)")]
    public float turnFadeEnd = 360f;

    [Header("Cuerpo y pies")]
    [Tooltip("Baja la cadera cuando un pie queda más bajo, para que la pierna llegue")]
    public bool lowerBody = true;
    [Tooltip("Inclina el pie para que apoye plano en la rampa")]
    public bool tiltFeet = true;
    [Tooltip("Qué tan rápido se ajusta a la superficie (más alto = más rápido)")]
    public float smoothing = 15f;
    [Tooltip("Qué tan rápido se enciende o apaga el IK al pisar o dejar el suelo")]
    public float weightSmoothing = 10f;

    [Header("Depuración")]
    [Tooltip("Dibuja los rayos en la vista Scene (verde = encontró suelo, rojo = no)")]
    public bool drawDebug = false;

    Animator anim;
    PlayerController player;
    Transform rootT;

    float ikWeight;
    float leftOffset, rightOffset;
    Vector3 leftNormal = Vector3.up, rightNormal = Vector3.up;

    FootTurnIK turnIK;
    bool turnIKLookedUp;
    readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    Transform leftUpper, leftLower, leftFootBone, rightUpper, rightLower, rightFootBone;
    float lastDrop;
    float upLimit, downLimit;

    void Awake()
    {
        anim = GetComponent<Animator>();
        player = GetComponentInParent<PlayerController>();
        rootT = player != null ? player.transform : transform;

        // OnAnimatorIK solo llega al objeto que tiene el Animator del modelo
        if (player != null && player.animator != null && player.animator != anim)
        {
            Debug.LogWarning("[FootIK] Está en '" + name + "' pero el Animator del personaje está en '" + player.animator.name + "'. " +
                             "Muévelo a ese objeto (y quita el Animator vacío que Unity agregó aquí). Se desactiva.", this);
            enabled = false;
        }
    }

    void Start()
    {
        if (anim != null && !anim.isHuman)
        {
            Debug.LogWarning("[FootIK] El Animator no es Humanoid (revisa el Rig del FBX); el IK de pies no funciona en Generic.", this);
            enabled = false;
            return;
        }

        if (anim != null)
        {
            leftUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFootBone = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLower = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFootBone = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        }

#if UNITY_EDITOR
        var ac = anim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        if (ac != null && ac.layers.Length > 0 && !ac.layers[0].iKPass)
            Debug.LogWarning("[FootIK] La capa base del Animator no tiene 'IK Pass', así que el IK no hace nada. " +
                             "Actívalo (Animator > Layers > engranaje de Base Layer) o regenera el controller con el Animator Builder.", this);
#endif
    }

    void OnDisable()
    {
        ikWeight = 0f;
        leftOffset = rightOffset = 0f;
        leftNormal = rightNormal = Vector3.up;
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || anim == null) return;

        // Si FootTurnIK está clavando los pies (quieto y girando) él manda: así no se pisan los objetivos del IK
        if (!turnIKLookedUp)
        {
            turnIK = GetComponent<FootTurnIK>();
            turnIKLookedUp = turnIK != null;
        }
        if (turnIK != null && turnIK.Busy)
        {
            ikWeight = 0f;
            leftOffset = rightOffset = 0f;
            leftNormal = rightNormal = Vector3.up;
            lastDrop = 0f;
            return;
        }

        float dt = Time.deltaTime;

        // Solo activo en el suelo y fuera del slide
        bool active = weight > 0f && (player == null || (player.IsGroundedStable && !player.IsSliding));
        ikWeight = Mathf.Lerp(ikWeight, active ? weight : 0f, 1f - Mathf.Exp(-weightSmoothing * dt));

        if (ikWeight < 0.001f)
        {
            ikWeight = 0f;
            leftOffset = rightOffset = 0f;
            leftNormal = rightNormal = Vector3.up;
            SetWeights(0f, 0f);
            lastDrop = 0f;
            return;
        }

        float k = 1f - Mathf.Exp(-smoothing * dt);

        // Altura del suelo justo bajo el personaje: es el "plano" de referencia de la animación
        Vector3 rootPos = rootT.position;
        float baseY = rootPos.y;
        RaycastHit hit;
        if (Cast(rootPos, out hit)) baseY = hit.point.y;

        // Límites según el largo real de la pierna de ESTE modelo
        float legLen = LegLength();
        upLimit = maxStepUp;
        downLimit = maxStepDown;
        if (legLen > 0.01f)
        {
            upLimit = Mathf.Min(maxStepUp, legLen * stepFraction);
            downLimit = Mathf.Min(maxStepDown, legLen * stepFraction);
        }

        // Agachado la pierna ya está muy doblada: los límites se reducen para que el pie no suba hasta el cuerpo
        float crouchK = player != null ? player.CrouchAmount : 0f;
        float limitScale = Mathf.Lerp(1f, crouchLimitScale, crouchK);
        upLimit *= limitScale;
        downLimit *= limitScale;

        // Al girar rápido el pie se mueve mucho y el suelo bajo él cambia de golpe: se baja la fuerza del IK
        float turnFade = 1f;
        if (player != null)
        {
            float t = Mathf.InverseLerp(turnFadeStart, Mathf.Max(turnFadeStart + 1f, turnFadeEnd), Mathf.Abs(player.YawRate));
            turnFade = Mathf.Lerp(1f, 0.3f, t);
        }

        Vector3 leftPos, rightPos, leftAnim, rightAnim;
        Quaternion leftRot, rightRot;
        Foot(AvatarIKGoal.LeftFoot, baseY, ref leftOffset, ref leftNormal, k, out leftPos, out leftRot, out leftAnim);
        Foot(AvatarIKGoal.RightFoot, baseY, ref rightOffset, ref rightNormal, k, out rightPos, out rightRot, out rightAnim);

        // Cadera: baja hasta el pie más bajo (el pie que sube simplemente dobla más la rodilla), con tope
        float drop = 0f;
        if (lowerBody)
        {
            drop = Mathf.Min(0f, Mathf.Min(leftOffset, rightOffset)) * ikWeight;
            if (legLen > 0.01f) drop = Mathf.Max(drop, -legLen * maxBodyDropFraction);
            // Solo se toca la cadera si de verdad hay que bajarla (así en terreno plano no interfiere con la animación)
            if (drop > -0.002f) drop = 0f;
        }
        if (drop < 0f) anim.bodyPosition += Vector3.up * drop;

        // Alcance de la pierna: el pie nunca queda más lejos de la cadera de lo que la pierna puede estirarse
        // ni más cerca de lo que puede doblarse. Así no se estira ni atraviesa el cuerpo.
        if (legLen > 0.01f)
        {
            leftPos = ClampReach(leftUpper, leftLower, leftFootBone, leftPos, leftAnim, drop);
            rightPos = ClampReach(rightUpper, rightLower, rightFootBone, rightPos, rightAnim, drop);
        }
        lastDrop = drop;

        float posW = ikWeight * turnFade;
        float rotWeight = tiltFeet ? posW : 0f;
        Apply(AvatarIKGoal.LeftFoot, leftPos, leftRot, posW, rotWeight);
        Apply(AvatarIKGoal.RightFoot, rightPos, rightRot, posW, rotWeight);
    }

    // Largo medio de las dos piernas (muslo + pantorrilla); 0 si faltan huesos
    float LegLength()
    {
        float l = LegLength(leftUpper, leftLower, leftFootBone);
        float r = LegLength(rightUpper, rightLower, rightFootBone);
        if (l <= 0f) return r;
        if (r <= 0f) return l;
        return (l + r) * 0.5f;
    }

    static float LegLength(Transform upper, Transform lower, Transform foot)
    {
        if (upper == null || lower == null || foot == null) return 0f;
        return Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, foot.position);
    }

    // Recorta el objetivo del pie al alcance real de la pierna. Nunca es más estricto que la propia animación.
    Vector3 ClampReach(Transform upper, Transform lower, Transform foot, Vector3 target, Vector3 animTarget, float drop)
    {
        float len = LegLength(upper, lower, foot);
        if (len <= 0f) return target;

        // Las posiciones de los huesos son las del cuadro anterior (ya incluían la cadera bajada): se corrige a la de ahora
        Vector3 hip = upper.position + Vector3.up * (drop - lastDrop);

        // Distancia que ya tenía el pie en la animación (sin IK): eso siempre se permite
        float animDist = (animTarget - hip).magnitude;
        float maxR = Mathf.Max(len * maxLegExtension, animDist);
        float minR = Mathf.Max(len * minLegFold, animDist * (1f - maxLegCompress));
        minR = Mathf.Min(minR, animDist);

        Vector3 d = target - hip;
        float dist = d.magnitude;
        if (dist < 0.0001f) return target;

        if (dist > maxR) return hip + d / dist * maxR;
        if (dist < minR) return hip + d / dist * minR;
        return target;
    }

    // Calcula dónde debe ir un pie: la posición de la animación, subida o bajada según el suelo que tiene debajo
    void Foot(AvatarIKGoal goal, float baseY, ref float offset, ref Vector3 normal, float k,
              out Vector3 pos, out Quaternion rot, out Vector3 animPosOut)
    {
        Vector3 animPos = anim.GetIKPosition(goal);
        animPosOut = animPos;
        Quaternion animRot = anim.GetIKRotation(goal);

        float targetOffset = 0f;
        Vector3 targetNormal = Vector3.up;

        RaycastHit hit;
        if (Cast(animPos, out hit) && Vector3.Angle(hit.normal, Vector3.up) <= maxSlopeAngle)
        {
            targetOffset = Mathf.Clamp(hit.point.y - baseY, -downLimit, upLimit);
            targetNormal = hit.normal;
        }

        float wanted = Mathf.Lerp(offset, targetOffset, k);
        offset = Mathf.MoveTowards(offset, wanted, maxOffsetSpeed * Time.deltaTime);
        normal = Vector3.Slerp(normal, targetNormal, k);

        pos = animPos + Vector3.up * offset;
        // La inclinación se limita para que el pie no quede torcido
        Quaternion tilt = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), maxFootTilt);
        rot = tilt * animRot;

        if (drawDebug) Debug.DrawLine(animPos, pos, Color.cyan);
    }

    // Rayo hacia abajo que nunca cuenta como suelo los colliders del propio jugador (en cualquier capa)
    bool Cast(Vector3 from, out RaycastHit hit)
    {
        Vector3 origin = from + Vector3.up * rayStartHeight;
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuffer, rayLength, groundMask, QueryTriggerInteraction.Ignore);

        hit = default(RaycastHit);
        bool found = false;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (h.collider == null || h.collider.transform.IsChildOf(rootT)) continue;
            if (h.distance < best)
            {
                best = h.distance;
                hit = h;
                found = true;
            }
        }

        if (drawDebug)
            Debug.DrawLine(origin, found ? hit.point : origin + Vector3.down * rayLength, found ? Color.green : Color.red);
        return found;
    }

    void Apply(AvatarIKGoal goal, Vector3 pos, Quaternion rot, float posWeight, float rotWeight)
    {
        anim.SetIKPositionWeight(goal, posWeight);
        anim.SetIKRotationWeight(goal, rotWeight);
        anim.SetIKPosition(goal, pos);
        anim.SetIKRotation(goal, rot);
    }

    void SetWeights(float posWeight, float rotWeight)
    {
        anim.SetIKPositionWeight(AvatarIKGoal.LeftFoot, posWeight);
        anim.SetIKPositionWeight(AvatarIKGoal.RightFoot, posWeight);
        anim.SetIKRotationWeight(AvatarIKGoal.LeftFoot, rotWeight);
        anim.SetIKRotationWeight(AvatarIKGoal.RightFoot, rotWeight);
    }
}
