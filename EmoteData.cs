// EmoteData.cs -> Assets/Scripts/EmoteData.cs
// Datos configurables por emote, incluyendo cambios temporizados de expresiones faciales.

using System;
using UnityEngine;

[Serializable]
public class EmoteFaceCue
{
    [Min(0f), Tooltip("Segundo del clip en que comienza esta expresión")]
    public float time;

    [Tooltip("Textura para ambos ojos (compatibilidad/atajo). Las texturas izquierda y derecha tienen prioridad si se asignan.")]
    public Texture eyes;
    [Tooltip("Textura del ojo izquierdo. Vacío = mantener la anterior")]
    public Texture leftEye;
    [Tooltip("Textura del ojo derecho. Vacío = mantener la anterior")]
    public Texture rightEye;
    [Tooltip("Textura de boca. Vacío = mantener la anterior")]
    public Texture mouth;
}

[CreateAssetMenu(menuName = "FanGame/Emote", fileName = "Emote")]
public class EmoteData : ScriptableObject
{
    public string displayName;
    public Sprite icon;
    public AnimationClip clip;

    [Header("Sonido")]
    [Tooltip("Sonido opcional que se reproduce al iniciar el emote")]
    public AudioClip sound;

    [Header("Expresiones faciales durante el emote")]
    [Tooltip("Agrega una entrada por cambio de expresión. El tiempo está en segundos desde el inicio del clip.")]
    public EmoteFaceCue[] faceCues = new EmoteFaceCue[0];

    [Header("Movimiento")]
    [Tooltip("Permite caminar mientras se reproduce el emote")]
    public bool walkable;
    [Range(0.05f, 1f), Tooltip("Multiplicador de velocidad mientras se camina durante este emote")]
    public float walkSpeedMultiplier = 0.35f;
    [Min(0.1f), Tooltip("Distancia horizontal acumulada antes de cancelar el emote caminable")]
    public float movementCancelDistance = 1.5f;
    [Tooltip("Cancela el emote si se presiona hacia atrás")]
    public bool cancelOnBackward = true;
    [Tooltip("Cancela al cambiar bruscamente de dirección mientras se camina")]
    public bool cancelOnSharpDirectionChange = true;
    [Range(30f, 180f), Tooltip("Ángulo mínimo de cambio de dirección para cancelar")]
    public float sharpDirectionChangeAngle = 75f;
    [Range(0.1f, 1f), Tooltip("Intensidad mínima de input para detectar un cambio brusco")]
    public float directionChangeInputThreshold = 0.6f;

    [Tooltip("Activado: al llegar a 'Loop End' vuelve a 'Loop Start' hasta que te muevas")]
    public bool loop;
    [Tooltip("Segundo del clip al que vuelve el loop")]
    public float loopStart;
    [Tooltip("Segundo donde corta para volver (0 = final del clip)")]
    public float loopEnd;

    public string Label
    {
        get { return string.IsNullOrEmpty(displayName) ? (clip != null ? clip.name : name) : displayName; }
    }

    public float LoopEndTime
    {
        get
        {
            float len = clip != null ? clip.length : 0f;
            return loopEnd > loopStart + 0.05f ? Mathf.Min(loopEnd, len) : len;
        }
    }
}
