using System;
using UnityEngine;

public class EyeTextureLoop : MonoBehaviour
{
    [Serializable]
    public class EyeFrame
    {
        public Texture leftEye;
        public Texture rightEye;

        [Min(0.01f)]
        public float duration = 0.1f;
    }

    [Header("Planos de los ojos")]
    public Renderer leftEyeRenderer;
    public Renderer rightEyeRenderer;

    [Header("Propiedad de textura del shader Standard")]
    public string textureProperty = "_MainTex";

    [Header("Frames en orden")]
    [Tooltip("Por ejemplo: ojos abiertos y luego cerrados. Repite la secuencia en bucle.")]
    public EyeFrame[] frames = new EyeFrame[2]
    {
        new EyeFrame { duration = 2f },
        new EyeFrame { duration = 0.12f }
    };

    MaterialPropertyBlock leftBlock;
    MaterialPropertyBlock rightBlock;
    MaterialPropertyBlock originalLeftBlock;
    MaterialPropertyBlock originalRightBlock;

    int texturePropertyId;
    int currentFrame;
    float frameTimer;

    void OnEnable()
    {
        leftBlock = new MaterialPropertyBlock();
        rightBlock = new MaterialPropertyBlock();
        originalLeftBlock = new MaterialPropertyBlock();
        originalRightBlock = new MaterialPropertyBlock();

        texturePropertyId = Shader.PropertyToID(textureProperty);

        if (leftEyeRenderer != null)
            leftEyeRenderer.GetPropertyBlock(originalLeftBlock);

        if (rightEyeRenderer != null)
            rightEyeRenderer.GetPropertyBlock(originalRightBlock);

        currentFrame = 0;
        frameTimer = 0f;
        ApplyCurrentFrame();
    }

    void Update()
    {
        if (frames == null || frames.Length == 0)
            return;

        frameTimer += Time.unscaledDeltaTime;

        while (frameTimer >= Mathf.Max(0.01f, frames[currentFrame].duration))
        {
            frameTimer -= Mathf.Max(0.01f, frames[currentFrame].duration);
            currentFrame = (currentFrame + 1) % frames.Length;
            ApplyCurrentFrame();
        }
    }

    void ApplyCurrentFrame()
    {
        if (frames == null ||
            frames.Length == 0 ||
            frames[currentFrame] == null)
        {
            return;
        }

        EyeFrame frame = frames[currentFrame];
        SetEyeTexture(leftEyeRenderer, frame.leftEye, leftBlock);
        SetEyeTexture(rightEyeRenderer, frame.rightEye, rightBlock);
    }

    void SetEyeTexture(
        Renderer target,
        Texture texture,
        MaterialPropertyBlock block)
    {
        if (target == null || texture == null)
            return;

        Material material = target.sharedMaterial;
        if (material == null || !material.HasProperty(texturePropertyId))
        {
            Debug.LogWarning(
                "[EyeTextureLoop] El material no tiene la propiedad " +
                textureProperty + ".",
                target);
            return;
        }

        target.GetPropertyBlock(block);
        block.SetTexture(texturePropertyId, texture);
        target.SetPropertyBlock(block);
    }

    void OnDisable()
    {
        if (leftEyeRenderer != null && originalLeftBlock != null)
            leftEyeRenderer.SetPropertyBlock(originalLeftBlock);

        if (rightEyeRenderer != null && originalRightBlock != null)
            rightEyeRenderer.SetPropertyBlock(originalRightBlock);
    }
}
