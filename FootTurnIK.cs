// FootTurnIK.cs  ->  Assets/Scripts/FootTurnIK.cs
// Pies al girar estando quieto: el cuerpo gira y los pies se quedan clavados al suelo; cuando se
// tuercen demasiado (footStepAngle) dan un paso para alcanzar al cuerpo. Así los pies siguen la
// dirección con un pequeño retraso en vez de girar patinando.
//
// No hace falta agregarlo a mano: PlayerController lo pone solo en el GameObject del Animator.
// Requisitos:
//   - Rig Humanoid (Avatar Humanoid en el FBX).
//   - "IK Pass" activado en la capa Base del Animator (el Animator Builder ya lo activa).
// Los valores (footStepAngle, footStepTime, footStepHeight) se ajustan en PlayerController.

using UnityEngine;

[DisallowMultipleComponent]
public class FootTurnIK : MonoBehaviour
{
    public PlayerController owner;

    Animator anim;
    readonly Foot left = new Foot(AvatarIKGoal.LeftFoot);
    readonly Foot right = new Foot(AvatarIKGoal.RightFoot);

    bool ikCalled;
    bool warned;
    float activeTime;

    /// <summary>true mientras este script controla los pies (clavados o volviendo a la animación). FootIK espera entonces.</summary>
    public bool Busy { get { return left.weight > 0.001f || right.weight > 0.001f; } }

    class Foot
    {
        public readonly AvatarIKGoal goal;
        public bool planted;
        public Vector3 pos;
        public Quaternion rot = Quaternion.identity;
        public float weight;
        public bool stepping;
        public float stepT;
        public Vector3 fromPos;
        public Quaternion fromRot = Quaternion.identity;

        public Foot(AvatarIKGoal g)
        {
            goal = g;
        }
    }

    void Awake()
    {
        anim = GetComponent<Animator>();
    }

    // Si pasa un rato quieto y Unity nunca llama a OnAnimatorIK, falta activar IK Pass en la capa Base
    void Update()
    {
        if (owner == null || ikCalled || warned) return;
        if (!owner.FeetPlantActive) return;

        activeTime += Time.deltaTime;
        if (activeTime > 1.5f)
        {
            warned = true;
            Debug.LogWarning("[FootTurnIK] Unity no está llamando a OnAnimatorIK, así que los pies no pueden dar pasos al girar. " +
                             "Activa 'IK Pass' en la capa Base del Animator (Animator > Layers > engranaje de 'Base Layer') " +
                             "o genera el controller otra vez con el Animator Builder. También hace falta un rig Humanoid.", this);
        }
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || owner == null || anim == null || !anim.isHuman) return;
        ikCalled = true;

        float dt = Time.deltaTime;
        bool active = owner.FeetPlantActive;

        UpdateFoot(left, right, active, dt);
        UpdateFoot(right, left, active, dt);
    }

    void UpdateFoot(Foot f, Foot other, bool active, float dt)
    {
        // Dónde quiere la animación el pie en este cuadro (ya sigue al cuerpo que gira)
        Vector3 animPos = anim.GetIKPosition(f.goal);
        Quaternion animRot = anim.GetIKRotation(f.goal);

        if (!active)
        {
            // Se suelta con un fundido corto para que el pie vuelva a la animación sin tirón
            f.planted = false;
            f.stepping = false;
            bool hadWeight = f.weight > 0f;
            f.weight = Mathf.MoveTowards(f.weight, 0f, dt / 0.15f);
            // Con el fundido terminado ya no toca los pies, así FootIK (suelo, rampas) puede usarlos sin que se los pisen
            if (hadWeight) Apply(f);
            return;
        }

        f.weight = Mathf.MoveTowards(f.weight, 1f, dt / 0.12f);

        if (!f.planted)
        {
            // Clava el pie donde está ahora
            f.planted = true;
            f.stepping = false;
            f.pos = animPos;
            f.rot = animRot;
        }

        if (f.stepping)
        {
            f.stepT += dt / Mathf.Max(0.05f, owner.footStepTime);
            float t = Mathf.Clamp01(f.stepT);
            float e = t * t * (3f - 2f * t); // suaviza salida y llegada
            f.pos = Vector3.Lerp(f.fromPos, animPos, e) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * owner.footStepHeight);
            f.rot = Quaternion.Slerp(f.fromRot, animRot, e);

            if (t >= 1f)
            {
                f.stepping = false;
                f.pos = animPos;
                f.rot = animRot;
            }
        }
        else
        {
            // ¿Cuánto se quedó torcido el pie respecto a donde lo quiere la animación?
            Quaternion delta = animRot * Quaternion.Inverse(f.rot);
            Vector3 fwd = Vector3.ProjectOnPlane(delta * Vector3.forward, Vector3.up);
            float twist = fwd.sqrMagnitude > 0.0001f ? Mathf.Abs(Vector3.SignedAngle(Vector3.forward, fwd, Vector3.up)) : 0f;

            // Un pie da el paso y el otro espera a que vaya por la mitad: se alternan en vez de saltar los dos a la vez
            bool otherBusy = other.stepping && other.stepT < 0.5f;
            if (twist > owner.footStepAngle && !otherBusy)
            {
                f.stepping = true;
                f.stepT = 0f;
                f.fromPos = f.pos;
                f.fromRot = f.rot;
            }
        }

        Apply(f);
    }

    void Apply(Foot f)
    {
        anim.SetIKPositionWeight(f.goal, f.weight);
        anim.SetIKRotationWeight(f.goal, f.weight);
        anim.SetIKPosition(f.goal, f.pos);
        anim.SetIKRotation(f.goal, f.rot);
    }
}
