// EmoteLibrary.cs  ->  Assets/Scripts/EmoteLibrary.cs
// Las 16 casillas de la rueda de emotes (8 por sección).

using UnityEngine;

[CreateAssetMenu(menuName = "FanGame/Emote Library", fileName = "EmoteLibrary")]
public class EmoteLibrary : ScriptableObject
{
    public const int SlotCount = 16;
    public EmoteData[] slots = new EmoteData[SlotCount];
}
