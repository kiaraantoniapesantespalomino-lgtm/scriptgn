// EmoteWheel.cs  ->  Assets/Scripts/EmoteWheel.cs
// Rueda de emotes estilo Fortnite, toda por código (sin prefabs): B la abre/cierra, clic izquierdo elige.
// Ponlo en el jugador (agrega solo el EmotePlayer) y asigna la biblioteca en el EmotePlayer.

using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(EmotePlayer))]
public class EmoteWheel : MonoBehaviour
{
    [Header("Tamaño (píxeles a 1920x1080)")]
    public float radius = 260f;
    [Range(0.15f, 0.6f), Tooltip("Tamaño del hueco central respecto al radio")]
    public float innerRatio = 0.34f;
    [Range(0f, 12f), Tooltip("Separación entre casillas, en grados")]
    public float gapDegrees = 3f;
    public float iconSize = 72f;

    [Header("Colores")]
    public Color backColor = new Color(0.45f, 0.47f, 0.50f, 0.45f);
    public Color slotColor = new Color(0.10f, 0.11f, 0.14f, 0.82f);
    public Color selectedColor = new Color(0.85f, 0.87f, 0.90f, 0.95f);
    public Color centerColor = new Color(0.03f, 0.04f, 0.06f, 0.95f);

    const int Count = 8;
    EmotePlayer player;
    Canvas canvas;
    RectTransform root;
    readonly Image[] slotImg = new Image[Count];
    readonly Image[] iconImg = new Image[Count];
    readonly Text[] label = new Text[Count];
    Text number;
    Text pageLabel;
    bool open, wasLocked;
    int hover = -1;
    int currentPage;

    int PageCount
    {
        get
        {
            int total = player != null && player.library != null && player.library.slots != null
                ? player.library.slots.Length
                : EmoteLibrary.SlotCount;
            return Mathf.Max(1, Mathf.CeilToInt(total / (float)Count));
        }
    }

    void Awake()
    {
        player = GetComponent<EmotePlayer>();
        Build();
    }

    void OnDisable()
    {
        ThirdPersonCamera.InputBlocked = false;
    }

    static Sprite MakeSprite(int size, float inner)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f, R = size * 0.5f - 1f, r = R * inner;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(R - d + 0.5f);
                if (inner > 0f) a = Mathf.Min(a, Mathf.Clamp01(d - r + 0.5f));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    Image MakeImage(string name, Sprite s, Color col, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root, false);
        var img = go.GetComponent<Image>();
        img.sprite = s;
        img.color = col;
        img.raycastTarget = false;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        return img;
    }

    Text MakeText(string name, Font font, int fontSize, Vector2 pos, float width)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(root, false);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.rectTransform.sizeDelta = new Vector2(width, fontSize * 1.6f);
        t.rectTransform.anchoredPosition = pos;
        return t;
    }

    void Build()
    {
        var go = new GameObject("EmoteWheelCanvas");
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        root = new GameObject("Wheel", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(go.transform, false);

        Sprite disc = MakeSprite(512, 0f);
        Sprite ring = MakeSprite(512, innerRatio);
        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Liberation Sans" }, 32);

        MakeImage("Back", disc, backColor, radius * 2.14f);

        float wedge = 45f - gapDegrees;
        float iconR = radius * (1f + innerRatio) * 0.5f;
        for (int i = 0; i < Count; i++)
        {
            float a = i * 45f;
            Vector2 dir = new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));

            var img = MakeImage("Slot" + (i + 1), ring, slotColor, radius * 2f);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = wedge / 360f;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(a - 22.5f + gapDegrees * 0.5f));
            slotImg[i] = img;

            iconImg[i] = MakeImage("Icon" + (i + 1), null, Color.white, iconSize);
            iconImg[i].rectTransform.anchoredPosition = dir * iconR;
            iconImg[i].preserveAspect = true;

            label[i] = MakeText("Label" + (i + 1), font, 24, dir * radius * 1.2f, 260f);
        }

        MakeImage("Center", disc, centerColor, radius * 2f * innerRatio * 0.88f);
        number = MakeText("Number", font, 64, Vector2.zero, 120f);
        number.fontStyle = FontStyle.Bold;

        pageLabel = MakeText("PageLabel", font, 20, new Vector2(0f, -radius * 0.55f), 220f);

        root.gameObject.SetActive(false);
    }

    void SetOpen(bool value)
    {
        open = value;
        root.gameObject.SetActive(value);
        ThirdPersonCamera.InputBlocked = value;
        if (value)
        {
            wasLocked = Cursor.lockState == CursorLockMode.Locked;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            hover = -1;
            Refresh();
        }
        else if (wasLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Refresh()
    {
        var lib = player.library;
        for (int i = 0; i < Count; i++)
        {
            int slot = currentPage * Count + i;
            EmoteData e = lib != null && lib.slots != null && slot < lib.slots.Length ? lib.slots[slot] : null;
            bool sel = i == hover;
            slotImg[i].color = sel ? selectedColor : slotColor;
            iconImg[i].sprite = e != null ? e.icon : null;
            iconImg[i].enabled = iconImg[i].sprite != null;
            iconImg[i].color = sel ? new Color(0.08f, 0.09f, 0.11f, 1f) : Color.white;
            label[i].text = e != null ? e.Label : "";
        }
        number.text = hover >= 0 ? (currentPage * Count + hover + 1).ToString() : "";
        pageLabel.text = "Sección " + (currentPage + 1) + "/" + PageCount + "  (Q/E)";
    }

    void Update()
    {
        if (GameInput.EmotePressed) SetOpen(!open);
        if (!open) return;

        if (GameInput.EmotePageNext)
        {
            currentPage = (currentPage + 1) % PageCount;
            hover = -1;
            Refresh();
        }
        else if (GameInput.EmotePagePrevious)
        {
            currentPage = (currentPage - 1 + PageCount) % PageCount;
            hover = -1;
            Refresh();
        }

        Vector2 d = GameInput.PointerPosition - (Vector2)root.position;
        float dist = d.magnitude / canvas.scaleFactor;
        int h = -1;
        if (dist > radius * innerRatio * 0.9f && dist < radius * 1.3f)
        {
            float ang = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            h = Mathf.RoundToInt(ang / 45f) % Count;
        }
        if (h != hover)
        {
            hover = h;
            Refresh();
        }

        int selectedSlot = currentPage * Count + hover;
        if (hover >= 0 && GameInput.ClickPressed && player.library != null &&
            player.library.slots != null && selectedSlot < player.library.slots.Length &&
            player.library.slots[selectedSlot] != null)
        {
            player.PlaySlot(selectedSlot);
            SetOpen(false);
        }
    }
}
