// FaceExpressionController.cs -> Assets/Scripts/FaceExpressionController.cs
// Cambia las texturas de los dos planos de ojos y el plano de boca según el tiempo del emote.
// Usa MaterialPropertyBlock: cambia la textura del Renderer sin crear copias de materiales.

using UnityEngine;
using UnityEngine.Serialization;

public class FaceExpressionController : MonoBehaviour
{
    [Header("Planos faciales")]
    [FormerlySerializedAs("eyesRenderer")]
    [Tooltip("Renderer del plano del ojo izquierdo")]
    public Renderer leftEyeRenderer;
    [Tooltip("Renderer del plano del ojo derecho")]
    public Renderer rightEyeRenderer;
    [Tooltip("Renderer del plano de la boca")]
    public Renderer mouthRenderer;

    [Header("Propiedades de textura del material")]
    [Tooltip("URP suele usar _BaseMap; Built-in suele usar _MainTex")]
    public string leftEyeTextureProperty = "_BaseMap";
    public string rightEyeTextureProperty = "_BaseMap";
    public string mouthTextureProperty = "_BaseMap";

    Texture originalLeftEye;
    Texture originalRightEye;
    Texture originalMouth;
    MaterialPropertyBlock leftEyeBlock;
    MaterialPropertyBlock rightEyeBlock;
    MaterialPropertyBlock mouthBlock;
    int leftEyePropertyId;
    int rightEyePropertyId;
    int mouthPropertyId;

    void Awake()
    {
        leftEyePropertyId = Shader.PropertyToID(leftEyeTextureProperty);
        rightEyePropertyId = Shader.PropertyToID(rightEyeTextureProperty);
        mouthPropertyId = Shader.PropertyToID(mouthTextureProperty);

        leftEyeBlock = new MaterialPropertyBlock();
        rightEyeBlock = new MaterialPropertyBlock();
        mouthBlock = new MaterialPropertyBlock();

        originalLeftEye = GetOriginalTexture(leftEyeRenderer, leftEyePropertyId);
        originalRightEye = GetOriginalTexture(rightEyeRenderer, rightEyePropertyId);
        originalMouth = GetOriginalTexture(mouthRenderer, mouthPropertyId);
    }

    static Texture GetOriginalTexture(Renderer target, int propertyId)
    {
        if (target == null || target.sharedMaterial == null || !target.sharedMaterial.HasProperty(propertyId))
            return null;
        return target.sharedMaterial.GetTexture(propertyId);
    }

    public void BeginEmote(EmoteData emote)
    {
        ApplyCueTextures(emote, 0f);
    }

    public void SetEmoteTime(EmoteData emote, float time)
    {
        ApplyCueTextures(emote, Mathf.Max(0f, time));
    }

    public void EndEmote()
    {
        SetTexture(leftEyeRenderer, leftEyePropertyId, originalLeftEye, leftEyeBlock);
        SetTexture(rightEyeRenderer, rightEyePropertyId, originalRightEye, rightEyeBlock);
        SetTexture(mouthRenderer, mouthPropertyId, originalMouth, mouthBlock);
    }

    void ApplyCueTextures(EmoteData emote, float time)
    {
        Texture leftEye = originalLeftEye;
        Texture rightEye = originalRightEye;
        Texture mouth = originalMouth;
        float latestLeftEyeTime = float.NegativeInfinity;
        float latestRightEyeTime = float.NegativeInfinity;
        float latestMouthTime = float.NegativeInfinity;

        if (emote != null && emote.faceCues != null)
        {
            for (int i = 0; i < emote.faceCues.Length; i++)
            {
                EmoteFaceCue cue = emote.faceCues[i];
                if (cue == null || cue.time > time) continue;

                // El antiguo campo Eyes funciona como atajo para aplicar la misma textura
                // a ambos ojos. Los campos específicos permiten expresiones asimétricas.
                Texture cueLeftEye = cue.leftEye != null ? cue.leftEye : cue.eyes;
                Texture cueRightEye = cue.rightEye != null ? cue.rightEye : cue.eyes;

                if (cueLeftEye != null && cue.time >= latestLeftEyeTime)
                {
                    leftEye = cueLeftEye;
                    latestLeftEyeTime = cue.time;
                }

                if (cueRightEye != null && cue.time >= latestRightEyeTime)
                {
                    rightEye = cueRightEye;
                    latestRightEyeTime = cue.time;
                }

                if (cue.mouth != null && cue.time >= latestMouthTime)
                {
                    mouth = cue.mouth;
                    latestMouthTime = cue.time;
                }
            }
        }

        SetTexture(leftEyeRenderer, leftEyePropertyId, leftEye, leftEyeBlock);
        SetTexture(rightEyeRenderer, rightEyePropertyId, rightEye, rightEyeBlock);
        SetTexture(mouthRenderer, mouthPropertyId, mouth, mouthBlock);
    }

    static void SetTexture(Renderer target, int propertyId, Texture texture, MaterialPropertyBlock block)
    {
        if (target == null) return;

        target.GetPropertyBlock(block);
        block.SetTexture(propertyId, texture);
        target.SetPropertyBlock(block);
    }
}
