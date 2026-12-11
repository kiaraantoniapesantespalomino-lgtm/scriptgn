// PlayerController.cs  ->  Assets/Scripts/PlayerController.cs
// Movimiento en tercera persona con CharacterController.
// Llena los parámetros del Animator que genera PlayerAnimatorBuilder:
//   MoveX, MoveY, Speed, SprintAmount, FallTime, LandTime (float) | IsGrounded, IsSprinting, IsSliding, IsCrouching (bool) | Jump, Land (trigger)
//
// Estilo Fortnite: el personaje gira hacia donde corres (360 libre, sin animaciones de strafe).
// Si mantienes clic derecho (apuntar) mira hacia donde apunta la cámara y usa el jog de 8 direcciones.

using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Referencias (el Scene Builder las asigna solo)")]
    public Transform cameraTransform;
    public Animator animator;

    [Header("Velocidades")]
    public float jogSpeed = 5f;
    public float sprintSpeed = 8.5f;
    [Tooltip("Qué tan rápido gira el personaje hacia su dirección")]
    public float rotationSpeed = 14f;
    [Tooltip("m/s². Más bajo = arranque más suave de idle a sprint")]
    public float acceleration = 16f;
    [Tooltip("m/s² al frenar o bajar de velocidad")]
    public float deceleration = 28f;
    [Range(0f, 1f), Tooltip("Control en el aire (1 = igual que en el suelo)")]
    public float airControl = 0.5f;

    [Header("Salto y gravedad")]
    public float jumpHeight = 1.5f;
    [Tooltip("Gravedad al subir (negativa). Si es muy fuerte el salto dura tan poco que las animaciones de salto/caída no alcanzan a reproducirse")]
    public float gravity = -20f;
    [Tooltip("Multiplicador de gravedad al caer. Más de 1 = caída más firme, pero valores altos (1.5+) acortan mucho el tiempo en el aire")]
    public float fallGravityMultiplier = 1.15f;
    public float maxFallSpeed = 45f;
    [Tooltip("Tiempo extra para poder saltar justo después de salir de un borde")]
    public float coyoteTime = 0.12f;

    [Header("Suelo y pendientes")]
    [Tooltip("Capas que cuentan como suelo. Por defecto ignora la capa 'Ignore Raycast' (el jugador)")]
    public LayerMask groundMask = ~(1 << 2);
    [Tooltip("Fuerza que lo mantiene pegado al suelo (evita rebotes en rampas)")]
    public float groundStick = 2f;

    [Header("Aterrizaje")]
    [Tooltip("Velocidad de impacto mínima para el golpe de aterrizaje")]
    public float landMinSpeed = 5f;
    [Tooltip("A esta velocidad de impacto el golpe es al máximo")]
    public float landMaxSpeed = 18f;
    [Range(0f, 1f), Tooltip("Cuánto frena al aterrizar fuerte")]
    public float landStagger = 0.5f;
    [Tooltip("Grados que se agacha hacia adelante al aterrizar fuerte")]
    public float landPitch = 12f;
    [Tooltip("Qué tan rápido se recupera del golpe (más alto = más rápido)")]
    public float landRecovery = 7f;
    [Tooltip("Muestra en la Console cada aterrizaje con su impacto")]
    public bool debugLanding = false;
    [Range(0f, 0.9f), Tooltip("En qué punto del clip de aterrizaje empieza. 0 = desde el principio (el golpe más fuerte y rápido). " +
                              "Más alto = solo se ve el tramo final, más suave. Necesita el controller generado con el Builder nuevo")]
    public float landClipStart = 0.2f;
    [Tooltip("Segundos que dura el tramo del clip que se reproduce. Más alto = movimiento más lento")]
    public float landPlaySeconds = 0.7f;
    [Tooltip("Segundos que tarda en entrar el aterrizaje (evita el tirón del primer cuadro)")]
    public float landFadeIn = 0.08f;

    [Header("Slide (Ctrl mientras corres)")]
    [Tooltip("Duración mínima del slide aunque sueltes Ctrl")]
    public float slideMinDuration = 1.2f;
    [Tooltip("Duración máxima si mantienes Ctrl")]
    public float slideMaxDuration = 3f;
    public float slideSpeed = 10f;
    public float slideEndSpeed = 3.5f;
    [Tooltip("Segundos que tarda en bajar de slideSpeed a slideEndSpeed")]
    public float slideDecay = 1.8f;

    [Header("Agacharse (Ctrl sin correr)")]
    [Tooltip("Velocidad al caminar agachado")]
    public float crouchSpeed = 2.6f;
    [Range(0.4f, 0.9f), Tooltip("Altura del collider agachado respecto a la de pie")]
    public float crouchHeightRatio = 0.65f;
    [Tooltip("Activado: cada Ctrl alterna agachado/de pie. Desactivado: agachado mientras mantienes Ctrl")]
    public bool crouchToggle = false;
    [Tooltip("Agachado el personaje mira hacia donde mira la cámara y usa las 8 direcciones (W, A, S, D). " +
             "Desactivado: gira hacia donde caminas y solo usa el clip hacia adelante")]
    public bool crouchStrafe = true;

    [Header("Giro en el sitio (pies)")]
    [Tooltip("Estando quieto, los pies quedan clavados al suelo y dan pasos cuando el cuerpo gira. " +
             "Necesita rig Humanoid e IK Pass en la capa Base (el Builder nuevo lo activa)")]
    public bool turnInPlace = true;
    [Tooltip("Estando quieto el cuerpo gira hacia donde mira la cámara cuando te pasas de 'Idle Turn Angle' (como en Fortnite)")]
    public bool idleTurnToCamera = true;
    [Range(15f, 150f), Tooltip("Grados de diferencia con la cámara para que el cuerpo empiece a girar estando quieto")]
    public float idleTurnAngle = 60f;
    [Tooltip("Velocidad máxima del giro en el sitio (grados por segundo). Más bajo = giro más lento y pasos más visibles")]
    public float idleTurnSpeed = 260f;
    [Range(15f, 90f), Tooltip("Cuánto se tuerce un pie antes de dar un paso para alcanzar al cuerpo")]
    public float footStepAngle = 40f;
    [Tooltip("Duración de cada paso (segundos)")]
    public float footStepTime = 0.22f;
    [Tooltip("Altura a la que sube el pie en cada paso (metros)")]
    public float footStepHeight = 0.07f;

    [Header("Pico")]
    [Tooltip("Activado: correr, agacharse y sostener usan las animaciones del pico. Desactivado: todo queda como siempre")]
    public bool usePickaxe = false;
    [Tooltip("Con el pico activo, el clic izquierdo lanza un golpe (solo la animación; el daño y los recursos van después)")]
    public bool pickaxeSwingOnClick = true;
    [Tooltip("Segundos mínimos entre un golpe y el siguiente")]
    public float pickSwingInterval = 0.55f;
    [Tooltip("Segundos que dura la animación de sacar el pico")]
    public float pickEquipSeconds = 0.8f;

    [Header("Cabeza")]
    [Range(0f, 1f), Tooltip("1 = la cabeza usa siempre el movimiento del idle (no se sacude al correr). 0 = como lo manda cada animación")]
    public float headStability = 1f;

    [Header("Animación")]
    [Tooltip("Velocidad de reproducción de todas las animaciones (1 = normal). Bájala si se ven muy rápidas")]
    public float animationSpeed = 1f;
    [Tooltip("Suavizado de MoveX/MoveY. Más alto = transiciones de locomoción más lentas")]
    public float blendDamping = 0.1f;

    [Header("Movimiento extra del cuerpo")]
    [Tooltip("Grados que se inclina hacia adelante al correr a tope")]
    public float sprintLean = 8f;
    [Tooltip("Grados máximos que se inclina al girar")]
    public float turnLean = 10f;
    public float leanSmoothing = 10f;

    [Header("Estilo de movimiento")]
    [Tooltip("Activado: el personaje siempre mira hacia donde apunta la cámara (strafe permanente)")]
    public bool alwaysStrafe = false;
    [Tooltip("Con Always Strafe: al correr (Shift) el personaje gira hacia donde corre en vez de mirar a la cámara. " +
             "Desactivado = sigue mirando a la cámara y el sprint se muestra hacia adelante")]
    public bool sprintBreaksStrafe = false;

    /// <summary>0 = trote, 1 = sprint a tope. Lo usa la cámara para el efecto de FOV.</summary>
    public float SprintAmount { get; private set; }

    /// <summary>0..1, sube al aterrizar fuerte y baja solo. Lo usa la cámara para el golpe.</summary>
    public float LandDip { get; private set; }

    /// <summary>0..1 suavizado, sube al agacharse. Lo usa la cámara para bajar la vista.</summary>
    public float CrouchAmount { get; private set; }

    public bool IsCrouching { get { return isCrouching; } }
        public bool IsSprintingRunning
    {
        get { return isSprinting && horizontalVelocity.magnitude > 0.1f; }
    }

    /// <summary>true cuando está quieto en el suelo: los pies se clavan y dan pasos al girar (lo usa FootTurnIK).</summary>
    public bool FeetPlantActive { get; private set; }

    /// <summary>Lo pone EmotePlayer mientras suena un emote: sin pasos de pies ni giro en el sitio.</summary>
    public bool Emoting { get; set; }

    /// <summary>En el suelo, con un pequeño margen para que no parpadee en escaleras o al pisar bordes (igual que IsGrounded del Animator).</summary>
    public bool IsGroundedStable { get { return Time.time - lastGroundedTime < 0.08f; } }

    /// <summary>true mientras dura el slide.</summary>
    public bool IsSliding { get { return isSliding; } }

    /// <summary>Velocidad de giro del cuerpo en grados por segundo (positivo = gira a la derecha).</summary>
    public float YawRate { get; private set; }

    CharacterController cc;
    Vector3 horizontalVelocity;
    float verticalVelocity;
    float fallTime;
    float lastGroundedTime = -999f;
    bool wasGrounded = true;
    bool isSprinting;

    bool isCrouching;
    
    bool crouchToggled;
    float standHeight;
    float footY;
    Vector3 standCenter;
    readonly Collider[] overlapBuffer = new Collider[8];

    bool isSliding;
    float slideElapsed;
    Vector3 slideDir;

    Transform visual;
    Quaternion visualBaseRotation = Quaternion.identity;
    float leanPitch, leanRoll, prevYaw;
    int landLayer = -1;
    bool landActive;
    float landTimer, landStrength;
    bool idleTurning;
    float stillTime;
    int pickHoldLayer = -1, headLayer = -1, pickCrouchLayer = -1;
    float pickCrouchWeight;
    bool pickaxeWasActive;
    float equipTimer, swingBusy, pickHoldWeight;
    int swingIndex;

    static readonly int MoveXId = Animator.StringToHash("MoveX");
    static readonly int MoveYId = Animator.StringToHash("MoveY");
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int SprintAmountId = Animator.StringToHash("SprintAmount");
    static readonly int FallTimeId = Animator.StringToHash("FallTime");
    static readonly int IsGroundedId = Animator.StringToHash("IsGrounded");
    static readonly int IsSprintingId = Animator.StringToHash("IsSprinting");
    static readonly int IsSlidingId = Animator.StringToHash("IsSliding");
    static readonly int IsCrouchingId = Animator.StringToHash("IsCrouching");
    static readonly int JumpId = Animator.StringToHash("Jump");
    static readonly int LandId = Animator.StringToHash("Land");
    static readonly int LandTimeId = Animator.StringToHash("LandTime");
    static readonly int HasPickaxeId = Animator.StringToHash("HasPickaxe");
    static readonly int PickEquipId = Animator.StringToHash("PickEquip");
    static readonly int PickSwing1Id = Animator.StringToHash("PickSwing1");
    static readonly int PickSwing2Id = Animator.StringToHash("PickSwing2");
    static readonly int PickBounceId = Animator.StringToHash("PickBounce");

    // Solo se escriben los parámetros que existen en el controller (evita avisos en la consola)
    readonly HashSet<int> animParams = new HashSet<int>();

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        standHeight = cc.height;
        standCenter = cc.center;
        footY = standCenter.y - standHeight * 0.5f; // los pies se quedan en el mismo sitio al agacharse
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            animator.applyRootMotion = false;

            if (animator.runtimeAnimatorController != null)
            {
                foreach (var p in animator.parameters)
                    animParams.Add(p.nameHash);
                landLayer = animator.GetLayerIndex("Landing");
                pickHoldLayer = animator.GetLayerIndex("PickHold");
                pickCrouchLayer = animator.GetLayerIndex("PickCrouchHold");
                headLayer = animator.GetLayerIndex("HeadIdle");

                if (landLayer < 0 || !animParams.Contains(LandId))
                    Debug.LogWarning("[PlayerController] Este Animator no tiene la capa 'Landing' o el parámetro 'Land'. " +
                                     "Genera el controller otra vez con el Animator Builder y asígnalo al modelo.", this);

                // La capa 'Landing' existe pero puede estar vacía si el clip de aterrizaje no estaba en el FBX al generar el controller
                if (landLayer >= 0 &&
                    !animator.HasState(landLayer, Animator.StringToHash("Land")) &&
                    !animator.HasState(landLayer, Animator.StringToHash("Landing.Land")))
                    Debug.LogWarning("[PlayerController] La capa 'Landing' no tiene el estado 'Land': probablemente el clip " +
                                     "JumpLand_NoWep_CMM_Additive no estaba en el FBX. El golpe de cámara/cuerpo funciona, pero sin animación de impacto. " +
                                     "Agrega el clip al FBX y genera el controller otra vez.", this);

                if (!animParams.Contains(IsCrouchingId))
                    Debug.LogWarning("[PlayerController] Este Animator no tiene el parámetro 'IsCrouching': " +
                                     "el personaje se agacha (collider y cámara) pero sin animación. " +
                                     "Genera el controller otra vez con el Animator Builder.", this);

                if (!animParams.Contains(LandTimeId))
                    Debug.LogWarning("[PlayerController] Este Animator no tiene el parámetro 'LandTime': el aterrizaje se reproduce completo " +
                                     "(landClipStart y landPlaySeconds no tienen efecto). Genera el controller otra vez con el Animator Builder.", this);

                if (usePickaxe && !animParams.Contains(HasPickaxeId))
                    Debug.LogWarning("[PlayerController] 'Use Pickaxe' está activado pero este Animator no tiene el parámetro 'HasPickaxe'. " +
                                     "Genera el controller otra vez con el Animator Builder (con los clips del pico en el FBX).", this);
            }

            // Pies que dan pasos al girar estando quieto (necesita Humanoid)
            if (turnInPlace)
            {
                if (!animator.isHuman)
                {
                    Debug.LogWarning("[PlayerController] El rig no es Humanoid: los pies no pueden dar pasos al girar (turnInPlace no hace nada).", this);
                }
                else
                {
                    var footIk = animator.GetComponent<FootTurnIK>();
                    if (footIk == null) footIk = animator.gameObject.AddComponent<FootTurnIK>();
                    footIk.owner = this;
                }
            }

            // El modelo (hijo) es lo que se inclina al correr
            if (animator.transform != transform)
            {
                visual = animator.transform;
                visualBaseRotation = visual.localRotation;
            }
        }

        prevYaw = transform.eulerAngles.y;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // El golpe del aterrizaje se recupera solo
        LandDip = Mathf.Lerp(LandDip, 0f, 1f - Mathf.Exp(-landRecovery * dt));

        // ---------- Input y dirección relativa a la cámara ----------
        Vector2 input = GameInput.Move;
        bool hasInput = input.sqrMagnitude > 0.01f;
        float camYaw = cameraTransform != null ? cameraTransform.eulerAngles.y : transform.eulerAngles.y;
        Vector3 moveDir = Quaternion.Euler(0f, camYaw, 0f) * new Vector3(input.x, 0f, input.y);

        // Durante un emote el clic derecho solo libera la cámara (lo maneja ThirdPersonCamera): no apunta ni gira al personaje
        bool aiming = GameInput.AimHeld && !Emoting;

        // ---------- Sprint ----------
        isSprinting = GameInput.SprintHeld && hasInput && input.y > 0.1f && !aiming && !isCrouching;

        // Strafe: al apuntar siempre; con Always Strafe también (salvo que sprintBreaksStrafe y estés corriendo)
        bool strafe = !Emoting && (aiming || (isCrouching && crouchStrafe) || (alwaysStrafe && !(sprintBreaksStrafe && isSprinting)));

        // ---------- Suelo ----------
        bool grounded = cc.isGrounded && verticalVelocity <= 0.01f;
        if (grounded && !wasGrounded) OnLanded(-verticalVelocity);
        wasGrounded = grounded;

        Vector3 groundNormal = Vector3.up;
        if (grounded)
        {
            lastGroundedTime = Time.time;
            fallTime = 0f;
            if (verticalVelocity < 0f) verticalVelocity = -groundStick; // pegado al suelo

            // Normal del suelo para seguir rampas sin rebotar
            Vector3 origin = transform.position + Vector3.up * (cc.radius + 0.1f);
            RaycastHit hit;
            if (Physics.SphereCast(origin, cc.radius * 0.9f, Vector3.down, out hit, cc.radius + 0.5f, groundMask, QueryTriggerInteraction.Ignore))
                groundNormal = hit.normal;
        }
        else if (verticalVelocity < 0f)
        {
            fallTime += dt; // solo cuenta mientras desciende
        }

        // ---------- Slide ----------
        float planar = horizontalVelocity.magnitude;
        bool slideStarted = false;
        if (!isSliding && grounded && isSprinting && GameInput.SlidePressed && planar > jogSpeed)
        {
            isSliding = true;
            slideStarted = true;
            slideElapsed = 0f;
            slideDir = transform.forward;
        }

        if (isSliding)
        {
            slideElapsed += dt;
            bool finished = slideElapsed >= slideMaxDuration ||
                            (slideElapsed >= slideMinDuration && !GameInput.SlideHeld);
            bool lostGround = !grounded && slideElapsed > 0.15f;
            if (finished || lostGround) isSliding = false;
        }

        // ---------- Salto ----------
        bool jumped = false;
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        if (GameInput.JumpPressed && canJump && (!isCrouching || CanStandUp()))
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastGroundedTime = -999f; // evita saltar dos veces con el coyote time
            isSliding = false;
            jumped = true;
            SetTrigger(JumpId);
        }

        // ---------- Agacharse (Ctrl; si vas corriendo, Ctrl es slide) ----------
        if (jumped) crouchToggled = false;
        if (crouchToggle && GameInput.CrouchPressed && !slideStarted && !isSliding)
            crouchToggled = !crouchToggled;
        bool wantsCrouch = crouchToggle ? crouchToggled : GameInput.CrouchHeld;
        bool onGround = Time.time - lastGroundedTime < 0.15f; // en el aire no se agacha
        bool shouldCrouch = wantsCrouch && onGround && !isSliding;
        if (!shouldCrouch && isCrouching && !CanStandUp())
            shouldCrouch = true; // hay techo encima: sigue agachado hasta que haya espacio
        if (shouldCrouch != isCrouching) SetCrouch(shouldCrouch);
        CrouchAmount = Mathf.Lerp(CrouchAmount, isCrouching ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));

        // ---------- Gravedad (firme al caer y no depende de los FPS) ----------
        float g = gravity * (verticalVelocity < 0f ? fallGravityMultiplier : 1f);
        float oldV = verticalVelocity;
        verticalVelocity = Mathf.Max(verticalVelocity + g * dt, -maxFallSpeed);
        float verticalMove = (grounded && !jumped) ? verticalVelocity : (oldV + verticalVelocity) * 0.5f;

        // ---------- Movimiento horizontal (con aceleración) ----------
        if (isSliding)
        {
            float t = Mathf.Clamp01(slideElapsed / Mathf.Max(0.01f, slideDecay));
            horizontalVelocity = slideDir * Mathf.Lerp(slideSpeed, slideEndSpeed, t);
        }
        else
        {
            float topSpeed = isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : jogSpeed);
            Vector3 target = moveDir * topSpeed;
            if (grounded) target *= 1f - landStagger * LandDip; // frena un poco tras un golpe fuerte
            float rate = target.magnitude >= horizontalVelocity.magnitude ? acceleration : deceleration;
            if (!grounded) rate *= airControl;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, rate * dt);
        }

        // ---------- Rotación ----------
        // Quieto en el suelo el giro es más pausado y los pies se quedan clavados y dan pasos (FootTurnIK).
        bool standingStill = turnInPlace && grounded && !isSliding && !hasInput && horizontalVelocity.sqrMagnitude < 0.04f && !Emoting;
        stillTime = standingStill ? stillTime + dt : 0f;
        FeetPlantActive = standingStill && stillTime > 0.25f; // espera a que el idle se asiente antes de clavar los pies

        if (!isSliding)
        {
            float turn = 1f - Mathf.Exp(-rotationSpeed * dt);
            Quaternion camRot = Quaternion.Euler(0f, camYaw, 0f);
            if (strafe)
            {
                if (standingStill) RotateInPlace(camRot, dt);
                else transform.rotation = Quaternion.Slerp(transform.rotation, camRot, turn);
            }
            else if (hasInput)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), turn);
            }
            else if (standingStill && idleTurnToCamera)
            {
                // Sin input: el cuerpo se queda quieto hasta que la cámara se aleja idleTurnAngle; entonces gira hasta alinearse
                float diff = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, camYaw));
                if (!idleTurning && diff > idleTurnAngle) idleTurning = true;
                if (idleTurning)
                {
                    RotateInPlace(camRot, dt);
                    if (Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, camYaw)) < 3f) idleTurning = false;
                }
            }
        }
        if (!standingStill) idleTurning = false;

        // ---------- Mover (siguiendo la pendiente si hay una) ----------
        Vector3 moveVel = horizontalVelocity;
        if (grounded && horizontalVelocity.sqrMagnitude > 0.0001f &&
            Vector3.Angle(groundNormal, Vector3.up) <= cc.slopeLimit)
        {
            moveVel = Vector3.ProjectOnPlane(horizontalVelocity, groundNormal).normalized * horizontalVelocity.magnitude;
        }

        cc.Move((moveVel + Vector3.up * verticalMove) * dt);

        float speedNow = new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude;
        // cc.velocity incluye escalones, esquinas y empujes de depenetración al chocar con estructuras,
        // y puede salir MAYOR que lo que pedimos mover. Para animación/FOV nunca debe pasar de la velocidad pedida.
        speedNow = Mathf.Min(speedNow, horizontalVelocity.magnitude);
        if (grounded) SprintAmount = Mathf.InverseLerp(jogSpeed, sprintSpeed, speedNow);

        // ---------- Inclinación del cuerpo ----------
        UpdateLean(dt, grounded);
        UpdateLanding(dt);
        UpdatePickaxe(dt);

        // ---------- Animator ----------
        if (animator == null) return;
        animator.speed = animationSpeed;

        bool groundedAnim = Time.time - lastGroundedTime < 0.08f; // margen para no parpadear en escaleras

        float mx, my;
        if (strafe && !isSliding)
        {
            // Strafe: dirección real de movimiento relativa a hacia dónde mira el personaje.
            // La distancia al centro sigue la velocidad (0 = idle, 1 = jog, 2 = sprint), así el
            // sprint hacia adelante (0,2) sí se alcanza (antes se cortaba en 1 y solo se veía el jog).
            Vector3 local = transform.InverseTransformDirection(new Vector3(cc.velocity.x, 0f, cc.velocity.z));
            Vector2 dir = new Vector2(local.x, local.z);
            if (dir.sqrMagnitude > 0.0001f) dir.Normalize();
            float mag = BlendFor(speedNow);
            mx = dir.x * mag;
            my = dir.y * mag;
        }
        else
        {
            // Libre 360: el personaje ya gira hacia donde corre, siempre es "hacia adelante".
            // MoveY sigue la velocidad real: 0 = idle, 1 = jog, 2 = sprint.
            mx = 0f;
            my = BlendFor(speedNow);
        }
        if (!groundedAnim)
        {
            Vector2 m = Vector2.ClampMagnitude(new Vector2(mx, my), 1f); // el blend tree de salto solo llega hasta 1
            mx = m.x;
            my = m.y;
        }

        SetFloat(MoveXId, mx, blendDamping);
        SetFloat(MoveYId, my, blendDamping);
        SetFloat(SpeedId, speedNow);
        SetFloat(SprintAmountId, SprintAmount); // lo usa el Animator para decidir el salto corriendo
        SetFloat(FallTimeId, fallTime);
        SetBool(IsGroundedId, groundedAnim);
        SetBool(IsSprintingId, isSprinting);
        SetBool(IsSlidingId, isSliding);
        SetBool(IsCrouchingId, isCrouching);
    }

    // Agachado el blend tree de crouch llega a radio 1 con crouchSpeed; de pie: 0 idle, 1 jog, 2 sprint
    float BlendFor(float s)
    {
        if (isCrouching) return Mathf.Clamp01(s / Mathf.Max(0.01f, crouchSpeed));
        return SpeedToBlend(s);
    }

    float SpeedToBlend(float s)
    {
        if (s <= jogSpeed) return s / Mathf.Max(0.01f, jogSpeed);
        return 1f + Mathf.Clamp01((s - jogSpeed) / Mathf.Max(0.01f, sprintSpeed - jogSpeed));
    }

    void SetCrouch(bool crouch)
    {
        isCrouching = crouch;
        float h = crouch ? standHeight * crouchHeightRatio : standHeight;
        h = Mathf.Max(h, cc.radius * 2f);
        cc.height = h;
        cc.center = new Vector3(standCenter.x, footY + h * 0.5f, standCenter.z);
    }

    // ¿Hay espacio para ponerse de pie? Revisa el tramo entre la cabeza agachada y la de pie.
    bool CanStandUp()
    {
        float r = cc.radius * 0.9f;
        float crouchedHead = footY + standHeight * crouchHeightRatio;
        Vector3 p = transform.position;
        Vector3 bottom = p + Vector3.up * (crouchedHead + 0.02f);
        Vector3 top = p + Vector3.up * Mathf.Max(footY + standHeight - r, crouchedHead + 0.03f);
        int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, overlapBuffer, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = overlapBuffer[i];
            if (c == cc || c.transform.IsChildOf(transform)) continue; // el propio jugador no cuenta
            return false;
        }
        return true;
    }

    void OnLanded(float impactSpeed)
    {
        if (impactSpeed < landMinSpeed) return;

        float strength = Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(landMinSpeed, landMaxSpeed, impactSpeed));
        LandDip = Mathf.Max(LandDip, strength); // golpe de cámara, cuerpo y frenado: no depende de ningún clip

        if (debugLanding)
            Debug.Log("[PlayerController] Aterrizaje: impacto " + impactSpeed.ToString("0.0") +
                      " m/s, fuerza " + strength.ToString("0.00") +
                      (landLayer >= 0 ? " (capa Landing OK)" : " (SIN capa Landing)"));

        if (animator == null) return;
        if (landLayer >= 0)
        {
            if (animParams.Contains(LandTimeId))
            {
                // El clip arranca en landClipStart y recorre el resto en landPlaySeconds; la capa entra con fundido (UpdateLanding)
                landActive = true;
                landTimer = 0f;
                landStrength = strength;
                animator.SetFloat(LandTimeId, landClipStart);
                animator.SetLayerWeight(landLayer, 0f);
            }
            else
            {
                animator.SetLayerWeight(landLayer, strength); // controller viejo: se reproduce completo
            }
        }
        SetTrigger(LandId);
    }

    // Avanza el tramo del clip de aterrizaje y sube/baja el peso de la capa
    void UpdateLanding(float dt)
    {
        if (!landActive || animator == null || landLayer < 0) return;

        landTimer += dt;
        float u = Mathf.Clamp01(landTimer / Mathf.Max(0.05f, landPlaySeconds));
        animator.SetFloat(LandTimeId, Mathf.Lerp(landClipStart, 1f, u));

        float fade = landFadeIn <= 0.001f ? 1f : Mathf.SmoothStep(0f, 1f, landTimer / landFadeIn);
        animator.SetLayerWeight(landLayer, landStrength * fade);

        if (u >= 1f)
        {
            landActive = false;
            animator.SetLayerWeight(landLayer, 0f);
            if (animParams.Contains(LandId)) animator.ResetTrigger(LandId);
        }
    }

    // Pico: parámetros del Animator, equipar, golpe con clic y peso de las capas. También la cabeza estable.
    void UpdatePickaxe(float dt)
    {
        if (animator == null) return;

        // La capa HeadIdle pone la cabeza con el movimiento del idle (sin sacudidas al correr)
        if (headLayer >= 0) animator.SetLayerWeight(headLayer, headStability);

        if (usePickaxe != pickaxeWasActive)
        {
            pickaxeWasActive = usePickaxe;
            if (usePickaxe)
            {
                equipTimer = pickEquipSeconds;
                SetTrigger(PickEquipId);
            }
            else
            {
                equipTimer = 0f;
                swingBusy = 0f;
            }
        }
        SetBool(HasPickaxeId, usePickaxe);

        if (swingBusy > 0f) swingBusy -= dt;
        if (equipTimer > 0f) equipTimer -= dt;

        // El primer clic con el cursor suelto solo lo captura la cámara, no cuenta como golpe
        if (usePickaxe && pickaxeSwingOnClick && equipTimer <= 0f && Cursor.lockState == CursorLockMode.Locked && GameInput.ClickPressed)
            PlayPickaxeSwing();

        // En el suelo los brazos ya vienen del correr con pico; la capa PickHold solo entra al equipar y en el aire
        if (pickHoldLayer >= 0)
        {
            float target = usePickaxe && (equipTimer > 0f || !IsGroundedStable) ? 1f : 0f;
            pickHoldWeight = Mathf.MoveTowards(pickHoldWeight, target, dt * 8f);
            animator.SetLayerWeight(pickHoldLayer, pickHoldWeight);
        }

        // Agachado con el pico: torso y brazos fijos en la pose de sostener, solo las piernas siguen el caminar
        if (pickCrouchLayer >= 0)
        {
            float tc = usePickaxe && isCrouching && IsGroundedStable ? 1f : 0f;
            pickCrouchWeight = Mathf.MoveTowards(pickCrouchWeight, tc, dt * 8f);
            animator.SetLayerWeight(pickCrouchLayer, pickCrouchWeight);
        }
    }

    /// <summary>Lanza el siguiente golpe del pico (alterna golpe 1 y 2). Lo usa el clic izquierdo y servirá para la mecánica.</summary>
    public void PlayPickaxeSwing()
    {
        if (!usePickaxe || swingBusy > 0f) return;
        swingIndex = swingIndex == 1 ? 2 : 1;
        SetTrigger(swingIndex == 1 ? PickSwing1Id : PickSwing2Id);
        swingBusy = pickSwingInterval;
    }

    /// <summary>Rebote del pico cuando el golpe choca con algo (para la mecánica).</summary>
    public void PlayPickaxeBounce()
    {
        if (usePickaxe) SetTrigger(PickBounceId);
    }

    // Giro del cuerpo estando quieto: arranca rápido y frena al llegar, sin parecer un robot
    void RotateInPlace(Quaternion target, float dt)
    {
        float diff = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, target.eulerAngles.y));
        float speed = Mathf.Lerp(90f, idleTurnSpeed, Mathf.InverseLerp(4f, 70f, diff));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, speed * dt);
    }

    void UpdateLean(float dt, bool grounded)
    {
        float yaw = transform.eulerAngles.y;
        float yawRate = Mathf.DeltaAngle(prevYaw, yaw) / dt;
        YawRate = yawRate;
        prevYaw = yaw;

        if (visual == null) return;

        bool leaning = grounded && !isSliding && !isCrouching;
        float speedFactor = Mathf.Clamp01(horizontalVelocity.magnitude / Mathf.Max(0.01f, jogSpeed));

        float targetPitch = (leaning ? sprintLean * SprintAmount : 0f) + landPitch * LandDip;
        float targetRoll = leaning ? -Mathf.Clamp(yawRate * 0.04f, -turnLean, turnLean) * speedFactor : 0f;

        float k = 1f - Mathf.Exp(-leanSmoothing * dt);
        leanPitch = Mathf.Lerp(leanPitch, targetPitch, k);
        leanRoll = Mathf.Lerp(leanRoll, targetRoll, k);

        visual.localRotation = Quaternion.Euler(leanPitch, 0f, leanRoll) * visualBaseRotation;
    }

    // ---------- Helpers del Animator ----------
    void SetFloat(int id, float value)
    {
        if (animParams.Contains(id)) animator.SetFloat(id, value);
    }

    void SetFloat(int id, float value, float damp)
    {
        if (animParams.Contains(id)) animator.SetFloat(id, value, damp, Time.deltaTime);
    }

    void SetBool(int id, bool value)
    {
        if (animParams.Contains(id)) animator.SetBool(id, value);
    }

    void SetTrigger(int id)
    {
        if (animParams.Contains(id)) animator.SetTrigger(id);
    }
}
