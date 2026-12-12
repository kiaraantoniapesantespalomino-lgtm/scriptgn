using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class EmoteLockerController : MonoBehaviour
{
    [Header("Datos")]
    [SerializeField] private EmotePlayer emotePlayer;
    [SerializeField] private EmoteData[] ownedEmotes;

    [Header("Colección: botones e iconos en el mismo orden")]
    [SerializeField] private Button[] emoteButtons;
    [SerializeField] private Image[] emoteIcons;

    [Header("Rueda: botones e iconos en el mismo orden")]
    [SerializeField] private Button[] slotButtons;
    [SerializeField] private Image[] slotIcons;
    [SerializeField] private Text selectedSlotLabel;
    [SerializeField] private Text statusLabel;

    [SerializeField, Min(0)] private int selectedSlot;

    private UnityAction[] emoteActions;
    private UnityAction[] slotActions;

    private void Awake()
    {
        CacheActions();
    }

    private void OnEnable()
    {
        CacheActions();
        for (int i = 0; i < emoteButtons.Length; i++)
            if (emoteButtons[i] != null)
                emoteButtons[i].onClick.AddListener(emoteActions[i]);
        for (int i = 0; i < slotButtons.Length; i++)
            if (slotButtons[i] != null)
                slotButtons[i].onClick.AddListener(slotActions[i]);
        Refresh();
    }

    private void OnDisable()
    {
        for (int i = 0; i < emoteButtons.Length; i++)
            if (emoteButtons[i] != null)
                emoteButtons[i].onClick.RemoveListener(emoteActions[i]);
        for (int i = 0; i < slotButtons.Length; i++)
            if (slotButtons[i] != null)
                slotButtons[i].onClick.RemoveListener(slotActions[i]);
    }

    private void Start()
    {
        if (emotePlayer == null || emotePlayer.library == null)
        {
            Debug.LogError("EmoteLockerController: asigna un EmotePlayer con EmoteLibrary.", this);
            enabled = false;
            return;
        }

        if (ownedEmotes == null || emoteIcons == null || emoteButtons.Length != ownedEmotes.Length ||
            emoteIcons.Length != ownedEmotes.Length)
        {
            Debug.LogError("EmoteLockerController: la colección necesita un EmoteData, botón e icono por cada elemento.", this);
            enabled = false;
            return;
        }

        if (slotIcons == null || emotePlayer.library.slots == null || slotButtons.Length == 0 ||
            slotButtons.Length != slotIcons.Length || slotButtons.Length > emotePlayer.library.slots.Length)
        {
            Debug.LogError("EmoteLockerController: asigna la misma cantidad de botones e iconos de slot que quieras mostrar.", this);
            enabled = false;
            return;
        }

        selectedSlot = Mathf.Clamp(selectedSlot, 0, slotButtons.Length - 1);
        Refresh();
    }

    private void CacheActions()
    {
        emoteButtons = emoteButtons ?? new Button[0];
        slotButtons = slotButtons ?? new Button[0];
        emoteActions = new UnityAction[emoteButtons.Length];
        slotActions = new UnityAction[slotButtons.Length];

        for (int i = 0; i < emoteActions.Length; i++)
        {
            int index = i;
            emoteActions[i] = () => EquipEmote(index);
        }
        for (int i = 0; i < slotActions.Length; i++)
        {
            int index = i;
            slotActions[i] = () => SelectSlot(index);
        }
    }

    private void SelectSlot(int slot)
    {
        if (slot < 0 || slot >= slotButtons.Length)
            return;

        selectedSlot = slot;
        RefreshSlotSelection();
    }

    private void EquipEmote(int inventoryIndex)
    {
        if (emotePlayer == null || ownedEmotes == null ||
            inventoryIndex < 0 || inventoryIndex >= ownedEmotes.Length)
            return;

        EmoteData emote = ownedEmotes[inventoryIndex];
        if (emote == null)
        {
            Debug.LogWarning("EmoteLockerController: el emote seleccionado no está asignado.", this);
            return;
        }

        if (emotePlayer.SetSlot(selectedSlot, emote))
        {
            if (statusLabel != null)
                statusLabel.text = emote.Label + " equipado en el slot " + (selectedSlot + 1);
            RefreshSlots();
        }
    }

    private void Refresh()
    {
        if (emoteIcons != null)
        {
            for (int i = 0; i < emoteIcons.Length; i++)
            {
                EmoteData emote = ownedEmotes != null && i < ownedEmotes.Length ? ownedEmotes[i] : null;
                if (emoteButtons != null && i < emoteButtons.Length && emoteButtons[i] != null)
                    emoteButtons[i].interactable = emote != null;
                if (emoteIcons[i] != null)
                {
                    emoteIcons[i].sprite = emote != null ? emote.icon : null;
                    emoteIcons[i].enabled = emote != null && emote.icon != null;
                }
            }
        }

        RefreshSlots();
        RefreshSlotSelection();
    }

    private void RefreshSlots()
    {
        if (emotePlayer == null || slotIcons == null)
            return;

        for (int i = 0; i < slotIcons.Length; i++)
        {
            if (slotIcons[i] == null)
                continue;

            EmoteData emote = emotePlayer.GetSlot(i);
            slotIcons[i].sprite = emote != null ? emote.icon : null;
            slotIcons[i].enabled = emote != null && emote.icon != null;
        }
    }

    private void RefreshSlotSelection()
    {
        if (selectedSlotLabel != null)
            selectedSlotLabel.text = "Slot " + (selectedSlot + 1);
    }
}
