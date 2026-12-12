using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public sealed class EmoteLockerSetupWindow : EditorWindow
{
    private GameObject lockerRoot;
    private GameObject playerRoot;
    private EmotePlayer emotePlayer;
    private EmoteLibrary emoteLibrary;
    private GameObject equippedPanel;
    private GameObject inventoryPanel;
    private Button cancelButton;
    private GameObject template;
    private Transform inventoryContent;
    private Image templateIcon;
    private RawImage templateRawIcon;
    private Text templateLabel;
    private InputField searchField;
    private readonly List<Button> slotButtons = new List<Button>();
    private readonly List<Image> slotIcons = new List<Image>();
    private readonly List<EmoteData> ownedEmotes = new List<EmoteData>();
    private Vector2 scroll;

    [MenuItem("Tools/FanGame/Configurar Casillero de Emotes")]
    private static void Open()
    {
        GetWindow<EmoteLockerSetupWindow>("Configurar Casillero");
    }

    private void OnEnable()
    {
        AutoDetect();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Detecta y conecta la escena existente. Revisa las referencias antes de aplicar. " +
            "Este asistente no crea ni mueve elementos de tu interfaz.",
            MessageType.Info);

        if (GUILayout.Button("Volver a detectar la escena"))
            AutoDetect();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Jugador", EditorStyles.boldLabel);
        lockerRoot = (GameObject)EditorGUILayout.ObjectField("Objeto Locker", lockerRoot, typeof(GameObject), true);
        playerRoot = (GameObject)EditorGUILayout.ObjectField("Objeto del jugador", playerRoot, typeof(GameObject), true);
        emotePlayer = (EmotePlayer)EditorGUILayout.ObjectField("EmotePlayer", emotePlayer, typeof(EmotePlayer), true);
        emoteLibrary = (EmoteLibrary)EditorGUILayout.ObjectField("EmoteLibrary", emoteLibrary, typeof(EmoteLibrary), false);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Paneles", EditorStyles.boldLabel);
        equippedPanel = (GameObject)EditorGUILayout.ObjectField("Panel de slots (Panel 2)", equippedPanel, typeof(GameObject), true);
        inventoryPanel = (GameObject)EditorGUILayout.ObjectField("Panel de inventario", inventoryPanel, typeof(GameObject), true);
        cancelButton = (Button)EditorGUILayout.ObjectField("Botón cancelar (opcional)", cancelButton, typeof(Button), true);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Plantilla de inventario", EditorStyles.boldLabel);
        template = (GameObject)EditorGUILayout.ObjectField("Template duplicable", template, typeof(GameObject), true);
        inventoryContent = (Transform)EditorGUILayout.ObjectField("Content", inventoryContent, typeof(Transform), true);
        templateIcon = (Image)EditorGUILayout.ObjectField("Image del icono", templateIcon, typeof(Image), true);
        templateRawIcon = (RawImage)EditorGUILayout.ObjectField("RawImage del icono", templateRawIcon, typeof(RawImage), true);
        templateLabel = (Text)EditorGUILayout.ObjectField("Texto del nombre (opcional)", templateLabel, typeof(Text), true);
        searchField = (InputField)EditorGUILayout.ObjectField("Buscar (opcional)", searchField, typeof(InputField), true);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Slots equipados", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("El orden de esta lista debe coincidir con los slots de EmoteLibrary y la rueda.", MessageType.None);
        int removeSlot = -1;
        for (int i = 0; i < slotButtons.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            slotButtons[i] = (Button)EditorGUILayout.ObjectField(
                "Slot " + (i + 1), slotButtons[i], typeof(Button), true);
            slotIcons[i] = (Image)EditorGUILayout.ObjectField("Icono", slotIcons[i], typeof(Image), true);
            if (GUILayout.Button("-", GUILayout.Width(24)))
                removeSlot = i;
            EditorGUILayout.EndHorizontal();
        }
        if (removeSlot >= 0)
        {
            slotButtons.RemoveAt(removeSlot);
            slotIcons.RemoveAt(removeSlot);
        }
        if (GUILayout.Button("Añadir slot"))
        {
            slotButtons.Add(null);
            slotIcons.Add(null);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Emotes que posee el jugador", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Solo se agregarán a la colección los EmoteData asignados aquí.", MessageType.None);
        int removeEmote = -1;
        for (int i = 0; i < ownedEmotes.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            ownedEmotes[i] = (EmoteData)EditorGUILayout.ObjectField(
                "Emote " + (i + 1), ownedEmotes[i], typeof(EmoteData), false);
            if (GUILayout.Button("-", GUILayout.Width(24)))
                removeEmote = i;
            EditorGUILayout.EndHorizontal();
        }
        if (removeEmote >= 0)
            ownedEmotes.RemoveAt(removeEmote);
        if (GUILayout.Button("Añadir emote"))
            ownedEmotes.Add(null);
        if (GUILayout.Button("Importar todos los EmoteData (solo pruebas)"))
        {
            if (EditorUtility.DisplayDialog(
                "Importar emotes",
                "Esto tratará todos los assets EmoteData del proyecto como emotes disponibles para este jugador. ¿Continuar?",
                "Importar",
                "Cancelar"))
            {
                ownedEmotes.Clear();
                ownedEmotes.AddRange(FindAssets<EmoteData>());
            }
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!CanApply()))
        {
            if (GUILayout.Button("Aplicar configuración al objeto Locker", GUILayout.Height(32)))
                ApplySetup();
        }
        if (!CanApply())
            EditorGUILayout.HelpBox("Asigna los campos obligatorios y corrige la cantidad de slots antes de aplicar.", MessageType.Warning);
    }

    private void AutoDetect()
    {
        lockerRoot = FindSceneObject("Locker");
        equippedPanel = FindChildObject(lockerRoot, "Panel 2");
        inventoryPanel = FindChildObject(lockerRoot, "PanelInventario");
        template = FindChildObject(inventoryPanel, "Template");
        inventoryContent = template != null ? template.transform.parent : null;

        templateIcon = template != null ? template.GetComponent<Image>() : null;
        if (templateIcon == null)
            templateIcon = FindChildComponent<Image>(template, "Image");
        templateRawIcon = template != null ? template.GetComponent<RawImage>() : null;
        if (templateRawIcon == null)
            templateRawIcon = FindChildComponent<RawImage>(template, "RawImage");
        if (templateIcon == null && templateRawIcon == null)
            templateIcon = FindFirstChildComponent<Image>(template);
        templateLabel = FindFirstChildComponent<Text>(template);
        GameObject searchObject = FindChildObject(inventoryPanel, "Buscar");
        searchField = searchObject != null
            ? searchObject.GetComponent<InputField>()
            : FindComponentInChildren<InputField>(inventoryPanel);
        cancelButton = FindButtonByName(inventoryPanel, "Cerrar", "Cancelar", "Back");

        slotButtons.Clear();
        slotIcons.Clear();
        if (equippedPanel != null)
        {
            Button[] foundButtons = equippedPanel.GetComponentsInChildren<Button>(true);
            Array.Sort(foundButtons, CompareHierarchyOrder);
            foreach (Button button in foundButtons)
            {
                if (button.gameObject == cancelButton?.gameObject)
                    continue;

                slotButtons.Add(button);
                slotIcons.Add(FindSlotIcon(button));
            }
        }

        EmotePlayer[] players = FindSceneComponents<EmotePlayer>();
        emotePlayer = players.Length == 1 ? players[0] : null;
        playerRoot = emotePlayer != null ? emotePlayer.gameObject : null;
        emoteLibrary = emotePlayer != null ? emotePlayer.library : null;
        if (emoteLibrary == null)
        {
            EmoteLibrary[] libraries = FindAssets<EmoteLibrary>();
            if (libraries.Length == 1)
                emoteLibrary = libraries[0];
        }

        Repaint();
    }

    private bool CanApply()
    {
        return lockerRoot != null &&
            emotePlayer != null &&
            emoteLibrary != null &&
            equippedPanel != null &&
            inventoryPanel != null &&
            template != null &&
            (templateIcon != null || templateRawIcon != null) &&
            slotButtons.Count > 0 &&
            slotButtons.Count == slotIcons.Count &&
            slotButtons.TrueForAll(button => button != null) &&
            ownedEmotes.TrueForAll(emote => emote != null);
    }

    private void ApplySetup()
    {
        if (!CanApply())
            return;

        if (emoteLibrary.slots == null || slotButtons.Count > emoteLibrary.slots.Length)
        {
            EditorUtility.DisplayDialog(
                "Configurar Casillero",
                "La cantidad de botones de slot supera la cantidad de espacios en EmoteLibrary.",
                "Aceptar");
            return;
        }

        Undo.RecordObject(emotePlayer, "Asignar EmoteLibrary al jugador");
        emotePlayer.library = emoteLibrary;
        EditorUtility.SetDirty(emotePlayer);

        EmoteLockerController controller = lockerRoot.GetComponent<EmoteLockerController>();
        if (controller == null)
            controller = Undo.AddComponent<EmoteLockerController>(lockerRoot);

        SerializedObject serializedController = new SerializedObject(controller);
        SetObject(serializedController, "emotePlayer", emotePlayer);
        SetObject(serializedController, "equippedPanel", equippedPanel);
        SetObject(serializedController, "inventoryPanel", inventoryPanel);
        SetObject(serializedController, "cancelInventoryButton", cancelButton);
        SetObject(serializedController, "inventoryContent", inventoryContent);
        SetObject(serializedController, "inventoryTemplate", template);
        SetObject(serializedController, "templateIcon", templateIcon);
        SetObject(serializedController, "templateRawIcon", templateRawIcon);
        SetObject(serializedController, "templateLabel", templateLabel);
        SetObject(serializedController, "searchField", searchField);
        SetArray(serializedController, "slotButtons", slotButtons.ToArray());
        SetArray(serializedController, "slotIcons", slotIcons.ToArray());
        SetArray(serializedController, "ownedEmotes", ownedEmotes.ToArray());
        serializedController.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(lockerRoot.scene);
        Selection.activeGameObject = lockerRoot;
        EditorGUIUtility.PingObject(lockerRoot);
        EditorUtility.DisplayDialog(
            "Casillero configurado",
            "Se añadió o actualizó EmoteLockerController en Locker. Guarda la escena y prueba en Play.",
            "Aceptar");
    }

    private void SetObject(SerializedObject target, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = target.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    private void SetArray(SerializedObject target, string propertyName, UnityEngine.Object[] values)
    {
        SerializedProperty property = target.FindProperty(propertyName);
        if (property == null || !property.isArray)
            return;

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static int CompareHierarchyOrder(Button left, Button right)
    {
        return string.CompareOrdinal(GetHierarchyPath(left.transform), GetHierarchyPath(right.transform));
    }

    private static string GetHierarchyPath(Transform transform)
    {
        var path = new Stack<string>();
        while (transform != null)
        {
            path.Push(transform.GetSiblingIndex().ToString("D4"));
            transform = transform.parent;
        }
        return string.Join("/", path.ToArray());
    }

    private static Image FindSlotIcon(Button button)
    {
        Image[] images = button.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
            if (image.transform != button.transform)
                return image;
        return null;
    }

    private static T FindChildComponent<T>(GameObject root, string childName) where T : Component
    {
        if (root == null)
            return null;
        Transform child = FindChild(root.transform, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static T FindFirstChildComponent<T>(GameObject root) where T : Component
    {
        if (root == null)
            return null;
        T[] components = root.GetComponentsInChildren<T>(true);
        foreach (T component in components)
            if (component.gameObject != root)
                return component;
        return null;
    }

    private static T FindComponentInChildren<T>(GameObject root) where T : Component
    {
        return root != null ? root.GetComponentInChildren<T>(true) : null;
    }

    private static Button FindButtonByName(GameObject root, params string[] names)
    {
        if (root == null)
            return null;
        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        foreach (Button button in buttons)
            foreach (string name in names)
                if (string.Equals(button.name, name, StringComparison.OrdinalIgnoreCase))
                    return button;
        return null;
    }

    private static GameObject FindChildObject(GameObject root, string childName)
    {
        Transform child = root != null ? FindChild(root.transform, childName) : null;
        return child != null ? child.gameObject : null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;
        foreach (Transform child in root)
        {
            if (string.Equals(child.name, childName, StringComparison.OrdinalIgnoreCase))
                return child;
            Transform match = FindChild(child, childName);
            if (match != null)
                return match;
        }
        return null;
    }

    private static GameObject FindSceneObject(string objectName)
    {
        GameObject[] objects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject item in objects)
            if (item.scene.IsValid() && string.Equals(item.name, objectName, StringComparison.OrdinalIgnoreCase))
                return item;
        return null;
    }

    private static T[] FindSceneComponents<T>() where T : Component
    {
        var results = new List<T>();
        T[] components = Resources.FindObjectsOfTypeAll<T>();
        foreach (T component in components)
            if (component.gameObject.scene.IsValid())
                results.Add(component);
        return results.ToArray();
    }

    private static T[] FindAssets<T>() where T : UnityEngine.Object
    {
        var results = new List<T>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                results.Add(asset);
        }
        return results.ToArray();
    }
}
