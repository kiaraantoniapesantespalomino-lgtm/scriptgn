using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class EmoteLockerController : MonoBehaviour
{
    [Header("Emotes del jugador")]
    [SerializeField] private EmotePlayer emotePlayer;
    [SerializeField] private EmoteData[] ownedEmotes;

    [Header("Paneles")]
    [SerializeField] private GameObject equippedPanel;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Button cancelInventoryButton;

    [Header("Slots equipados: mismo orden que EmoteLibrary")]
    [SerializeField] private Button[] slotButtons;
    [SerializeField] private Image[] slotIcons;
    [SerializeField] private Text selectedSlotLabel;
    [SerializeField] private Text statusLabel;

    [Header("Inventario")]
    [SerializeField] private Transform inventoryContent;
    [SerializeField] private GameObject inventoryTemplate;
    [SerializeField] private Image templateIcon;
    [SerializeField] private RawImage templateRawIcon;
    [SerializeField] private Text templateLabel;
    [SerializeField] private InputField searchField;

    private readonly List<GameObject> inventoryItems = new List<GameObject>();
    private UnityAction[] slotActions;
    private int selectedSlot = -1;

    private void OnEnable()
    {
        BindSlotButtons();
        if (cancelInventoryButton != null)
            cancelInventoryButton.onClick.AddListener(CloseInventory);
        if (searchField != null)
            searchField.onValueChanged.AddListener(FilterInventory);
    }

    private void Start()
    {
        if (inventoryContent == null && inventoryTemplate != null)
            inventoryContent = inventoryTemplate.transform.parent;

        if (!ValidateSetup())
        {
            enabled = false;
            return;
        }

        inventoryTemplate.SetActive(false);
        if (searchField != null)
            searchField.SetTextWithoutNotify(string.Empty);
        BuildInventory();
        ShowEquippedPanel();
        RefreshEquippedSlots();
    }

    private void OnDisable()
    {
        UnbindSlotButtons();
        if (cancelInventoryButton != null)
            cancelInventoryButton.onClick.RemoveListener(CloseInventory);
        if (searchField != null)
            searchField.onValueChanged.RemoveListener(FilterInventory);
        ClearInventoryItems();
    }

    private void BindSlotButtons()
    {
        if (slotButtons == null)
            return;

        slotActions = new UnityAction[slotButtons.Length];
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slot = i;
            slotActions[i] = () => OpenInventoryForSlot(slot);
            if (slotButtons[i] != null)
                slotButtons[i].onClick.AddListener(slotActions[i]);
        }
    }

    private void UnbindSlotButtons()
    {
        if (slotButtons == null || slotActions == null)
            return;

        for (int i = 0; i < slotButtons.Length && i < slotActions.Length; i++)
            if (slotButtons[i] != null && slotActions[i] != null)
                slotButtons[i].onClick.RemoveListener(slotActions[i]);
        slotActions = null;
    }

    private bool ValidateSetup()
    {
        bool valid = true;
        if (emotePlayer == null || emotePlayer.library == null)
        {
            Debug.LogError("EmoteLockerController: asigna el EmotePlayer del jugador y su EmoteLibrary.", this);
            valid = false;
        }
        if (equippedPanel == null || inventoryPanel == null)
        {
            Debug.LogError("EmoteLockerController: asigna los paneles de slots e inventario.", this);
            valid = false;
        }
        if (slotButtons == null || slotIcons == null || slotButtons.Length == 0 ||
            slotButtons.Length != slotIcons.Length)
        {
            Debug.LogError("EmoteLockerController: asigna un botón y un icono por cada slot equipado.", this);
            valid = false;
        }
        else if (emotePlayer != null && emotePlayer.library != null &&
                 (emotePlayer.library.slots == null || slotButtons.Length > emotePlayer.library.slots.Length))
        {
            Debug.LogError("EmoteLockerController: hay más botones de slot que slots en EmoteLibrary.", this);
            valid = false;
        }
        if (inventoryContent == null || inventoryTemplate == null ||
            (templateIcon == null && templateRawIcon == null))
        {
            Debug.LogError("EmoteLockerController: asigna Content, Template y su Image o RawImage de icono.", this);
            valid = false;
        }
        if (ownedEmotes == null)
        {
            Debug.LogError("EmoteLockerController: asigna la lista de EmoteData que posee el jugador (puede estar vacía).", this);
            valid = false;
        }

        return valid;
    }

    private void OpenInventoryForSlot(int slot)
    {
        if (slot < 0 || slot >= slotButtons.Length)
            return;

        selectedSlot = slot;
        if (selectedSlotLabel != null)
            selectedSlotLabel.text = "Eligiendo emote para slot " + (slot + 1);
        equippedPanel.SetActive(false);
        inventoryPanel.SetActive(true);
        if (searchField != null)
            searchField.SetTextWithoutNotify(string.Empty);
        FilterInventory(string.Empty);
    }

    private void ShowEquippedPanel()
    {
        if (equippedPanel != null)
            equippedPanel.SetActive(true);
        if (inventoryPanel != null)
            inventoryPanel.SetActive(false);
    }

    private void CloseInventory()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(false);
        if (equippedPanel != null)
            equippedPanel.SetActive(true);
        selectedSlot = -1;
    }

    private void EquipOwnedEmote(EmoteData emote)
    {
        if (selectedSlot < 0)
        {
            Debug.LogWarning("EmoteLockerController: primero selecciona un slot equipado.", this);
            return;
        }
        if (emote == null)
        {
            Debug.LogWarning("EmoteLockerController: el elemento del inventario no tiene EmoteData.", this);
            return;
        }

        if (!emotePlayer.SetSlot(selectedSlot, emote))
            return;

        if (statusLabel != null)
            statusLabel.text = emote.Label + " equipado";
        RefreshEquippedSlots();
        CloseInventory();
    }

    private void BuildInventory()
    {
        ClearInventoryItems();
        if (ownedEmotes == null)
            return;

        for (int i = 0; i < ownedEmotes.Length; i++)
        {
            EmoteData emote = ownedEmotes[i];
            if (emote == null)
            {
                Debug.LogWarning("EmoteLockerController: el elemento " + (i + 1) + " de ownedEmotes está vacío.", this);
                continue;
            }

            GameObject item = Instantiate(inventoryTemplate, inventoryContent, false);
            item.name = "Emote - " + emote.Label;
            item.SetActive(true);
            inventoryItems.Add(item);

            Image icon = templateIcon != null
                ? FindClonedComponent<Image>(templateIcon, item.transform)
                : null;
            RawImage rawIcon = templateRawIcon != null
                ? FindClonedComponent<RawImage>(templateRawIcon, item.transform)
                : null;
            Graphic targetGraphic = (Graphic)icon ?? rawIcon;
            Button button = item.GetComponent<Button>();
            if (button == null)
                button = item.AddComponent<Button>();
            if (button.targetGraphic == null)
                button.targetGraphic = targetGraphic;
            Text label = templateLabel != null
                ? FindClonedComponent<Text>(templateLabel, item.transform)
                : null;

            if (button.targetGraphic == null || (icon == null && rawIcon == null))
            {
                Debug.LogError("EmoteLockerController: Template necesita un Graphic para mostrar y pulsar el emote.", item);
                item.SetActive(false);
                continue;
            }

            if (icon != null)
            {
                icon.sprite = emote.icon;
                icon.enabled = emote.icon != null;
            }
            if (rawIcon != null)
            {
                rawIcon.texture = emote.icon != null ? emote.icon.texture : null;
                if (emote.icon != null && emote.icon.texture != null)
                {
                    Rect spriteRect = emote.icon.rect;
                    rawIcon.uvRect = new Rect(
                        spriteRect.x / emote.icon.texture.width,
                        spriteRect.y / emote.icon.texture.height,
                        spriteRect.width / emote.icon.texture.width,
                        spriteRect.height / emote.icon.texture.height);
                }
                rawIcon.enabled = emote.icon != null;
            }
            if (label != null)
                label.text = emote.Label;

            button.onClick.AddListener(() => EquipOwnedEmote(emote));
        }
    }

    private T FindClonedComponent<T>(T source, Transform cloneRoot) where T : Component
    {
        if (source == null)
            return null;

        int[] path = GetRelativePath(inventoryTemplate.transform, source.transform);
        if (path == null)
            return null;

        Transform cloneTransform = cloneRoot;
        for (int i = 0; i < path.Length && cloneTransform != null; i++)
            cloneTransform = path[i] < cloneTransform.childCount ? cloneTransform.GetChild(path[i]) : null;
        return cloneTransform != null ? cloneTransform.GetComponent<T>() : null;
    }

    private int[] GetRelativePath(Transform root, Transform child)
    {
        if (root == child)
            return new int[0];

        var indices = new Stack<int>();
        Transform current = child;
        while (current != null && current != root)
        {
            indices.Push(current.GetSiblingIndex());
            current = current.parent;
        }

        return current == root ? indices.ToArray() : null;
    }

    private void FilterInventory(string query)
    {
        string normalizedQuery = string.IsNullOrEmpty(query) ? string.Empty : query.Trim();
        for (int i = 0; i < inventoryItems.Count; i++)
        {
            GameObject item = inventoryItems[i];
            bool matches = string.IsNullOrEmpty(normalizedQuery) ||
                item.name.IndexOf(normalizedQuery, System.StringComparison.OrdinalIgnoreCase) >= 0;
            item.SetActive(matches);
        }
    }

    private void RefreshEquippedSlots()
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

    private void ClearInventoryItems()
    {
        for (int i = 0; i < inventoryItems.Count; i++)
        {
            GameObject item = inventoryItems[i];
            if (item == null)
                continue;

            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }
        inventoryItems.Clear();
    }
}
