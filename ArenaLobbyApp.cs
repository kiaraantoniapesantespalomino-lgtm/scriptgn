using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
[ExecuteAlways]
public sealed class ArenaLobbyApp : MonoBehaviour
{
    private static readonly Color Ink = new Color32(9, 14, 28, 255);
    private static readonly Color Panel = new Color32(18, 27, 48, 245);
    private static readonly Color PanelLight = new Color32(29, 42, 69, 255);
    private static readonly Color Cyan = new Color32(44, 224, 242, 255);
    private static readonly Color Purple = new Color32(156, 105, 255, 255);
    private static readonly Color Muted = new Color32(157, 176, 205, 255);
    private static readonly Color White = new Color32(244, 248, 255, 255);
    private readonly string[] tabs = { "LOBBY", "CASILLERO", "TIENDA", "PASE", "ESTADÍSTICAS" };
    private readonly List<GameObject> pages = new List<GameObject>();
    private readonly List<Button> tabButtons = new List<Button>();
    private readonly HashSet<string> owned = new HashSet<string> { "NOVA", "PULSO" };
    private readonly HashSet<int> claimedRewards = new HashSet<int>();
    private Font font;
    private Transform pageRoot;
    private Text creditsText;
    private Text toastText;
    private string equipped = "NOVA";
    private int credits = 1200;
    private int level = 18;
    private int xp = 720;
    private int activeTab;
    private float toastUntil;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartLobby()
    {
        if (FindObjectOfType<ArenaLobbyApp>() != null)
            return;
        var root = new GameObject("ArenaLobbyApp");
        root.AddComponent<ArenaLobbyApp>();
    }
    private void Awake()
    {
        if (!Application.isPlaying && transform.Find("Arena Canvas") != null)
            return;

        BuildLobbyUI();
    }

    private void OnEnable()
    {
        if (Application.isPlaying && toastText == null)
            BuildLobbyUI();
    }

    private void BuildLobbyUI()
    {
        font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        var existingCanvas = transform.Find("Arena Canvas");
        if (existingCanvas != null)
        {
            if (Application.isPlaying)
                Destroy(existingCanvas.gameObject);
            else
                DestroyImmediate(existingCanvas.gameObject);
        }
        BuildCanvas();
        ShowPage(0);
    }
    private void Update()
    {
        if (toastText != null && Time.unscaledTime > toastUntil)
            toastText.gameObject.SetActive(false);
    }
    private void BuildCanvas()
    {
        var canvasObject = new GameObject("Arena Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        if (FindObjectOfType<EventSystem>() == null)
        {
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(transform, false);
        }
        var background = Rect("Background", canvasObject.transform);
        Stretch(background);
        Image(background, Ink);
        var glow = Rect("Ambient glow", canvasObject.transform);
        glow.anchorMin = new Vector2(0.48f, 0.03f);
        glow.anchorMax = new Vector2(1.05f, 1.05f);
        glow.offsetMin = Vector2.zero;
        glow.offsetMax = Vector2.zero;
        Image(glow, new Color32(26, 65, 107, 60));
        BuildHeader(canvasObject.transform);
        BuildNavigation(canvasObject.transform);
        var content = Rect("Content", canvasObject.transform);
        content.anchorMin = new Vector2(0.04f, 0.07f);
        content.anchorMax = new Vector2(0.96f, 0.79f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        pageRoot = content;
        BuildLobby();
        BuildLocker();
        BuildStore();
        BuildBattlePass();
        BuildStats();
        toastText = Label("Toast", canvasObject.transform, "", 18, White, TextAnchor.MiddleCenter);
        toastText.rectTransform.anchorMin = new Vector2(0.3f, 0.02f);
        toastText.rectTransform.anchorMax = new Vector2(0.7f, 0.09f);
        toastText.rectTransform.offsetMin = Vector2.zero;
        toastText.rectTransform.offsetMax = Vector2.zero;
        Image(toastText.rectTransform, new Color32(35, 205, 178, 240));
        toastText.gameObject.SetActive(false);
    }
    private void BuildHeader(Transform parent)
    {
        var header = Rect("Header", parent);
        header.anchorMin = new Vector2(0.04f, 0.84f);
        header.anchorMax = new Vector2(0.96f, 0.98f);
        header.offsetMin = Vector2.zero;
        header.offsetMax = Vector2.zero;
        var brand = Label("Brand", header, "NEXUS", 28, White, TextAnchor.MiddleLeft);
        brand.fontStyle = FontStyle.Bold;
        brand.rectTransform.anchorMin = new Vector2(0, 0.25f);
        brand.rectTransform.anchorMax = new Vector2(0.18f, 0.95f);
        brand.rectTransform.offsetMin = Vector2.zero;
        brand.rectTransform.offsetMax = Vector2.zero;
        var season = Label("Season", header, "TEMPORADA 06  /  PROTOCOLO: AURORA", 12, Muted, TextAnchor.MiddleLeft);
        season.rectTransform.anchorMin = new Vector2(0, 0);
        season.rectTransform.anchorMax = new Vector2(0.42f, 0.38f);
        season.rectTransform.offsetMin = Vector2.zero;
        season.rectTransform.offsetMax = Vector2.zero;
        var player = Label("Player", header, "◆  JUGADOR 01     NIV. " + level, 14, White, TextAnchor.MiddleRight);
        player.rectTransform.anchorMin = new Vector2(0.61f, 0.2f);
        player.rectTransform.anchorMax = new Vector2(0.86f, 0.85f);
        player.rectTransform.offsetMin = Vector2.zero;
        player.rectTransform.offsetMax = Vector2.zero;
        var wallet = ButtonObject("Wallet", header, "◈  " + credits, 15, Cyan, PanelLight);
        wallet.GetComponent<RectTransform>().anchorMin = new Vector2(0.88f, 0.22f);
        wallet.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.85f);
        wallet.GetComponent<RectTransform>().offsetMin = Vector2.zero;
        wallet.GetComponent<RectTransform>().offsetMax = Vector2.zero;
        creditsText = wallet.GetComponentInChildren<Text>();
        wallet.onClick.AddListener(() => Notify("Saldo de créditos: " + credits));
    }
    private void BuildNavigation(Transform parent)
    {
        var nav = Rect("Navigation", parent);
        nav.anchorMin = new Vector2(0.04f, 0.80f);
        nav.anchorMax = new Vector2(0.96f, 0.83f);
        nav.offsetMin = Vector2.zero;
        nav.offsetMax = Vector2.zero;
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            var button = ButtonObject(tabs[i], nav, tabs[i], 13, Muted, Color.clear);
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(i * 0.16f, 0);
            rect.anchorMax = new Vector2((i + 1) * 0.16f, 1);
            rect.offsetMin = new Vector2(4, 0);
            rect.offsetMax = new Vector2(-4, 0);
            button.onClick.AddListener(() => ShowPage(index));
            tabButtons.Add(button);
        }
    }
    private void BuildLobby()
    {
        var page = NewPage("Lobby");
        var left = Card("Lobby intro", page, new Vector2(0.02f, 0.08f), new Vector2(0.57f, 0.95f));
        Label("Eyebrow", left, "ARENA / TEMPORADA 06", 13, Cyan, new Vector2(0.07f, 0.76f), new Vector2(0.8f, 0.9f), TextAnchor.MiddleLeft);
        var title = Label("Title", left, "LISTO PARA\nEL DESCENSO", 48, White, new Vector2(0.07f, 0.48f), new Vector2(0.9f, 0.78f), TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        Label("Subtitle", left, "Elige tu equipo, ajusta tu estilo y entra en la arena.", 16, Muted,
            new Vector2(0.07f, 0.37f), new Vector2(0.9f, 0.48f), TextAnchor.MiddleLeft);
        var avatar = Card("Avatar showcase", left, new Vector2(0.62f, 0.12f), new Vector2(0.93f, 0.84f), new Color32(34, 51, 82, 255));
        Label("Avatar icon", avatar, "✦", 110, Cyan, new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.85f), TextAnchor.MiddleCenter);
        Label("Equipped", avatar, equipped + "  /  EQUIPADO", 13, White,
            new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.22f), TextAnchor.MiddleCenter);
        var play = ButtonObject("Play", left, "BUSCAR PARTIDA   →", 18, Ink, Cyan);
        var playRect = play.GetComponent<RectTransform>();
        playRect.anchorMin = new Vector2(0.07f, 0.12f);
        playRect.anchorMax = new Vector2(0.51f, 0.27f);
        playRect.offsetMin = Vector2.zero;
        playRect.offsetMax = Vector2.zero;
        play.onClick.AddListener(() => Notify("Emparejamiento de demostración: ¡listo!"));
        var right = Card("Daily missions", page, new Vector2(0.60f, 0.08f), new Vector2(0.98f, 0.95f));
        Label("Missions title", right, "DESAFÍOS DE HOY", 20, White, new Vector2(0.08f, 0.78f), new Vector2(0.92f, 0.92f), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        Mission(right, "Completa una partida", "0 / 1", "250 XP", 0.62f);
        Mission(right, "Juega con un compañero", "0 / 1", "250 XP", 0.40f);
        Mission(right, "Visita el campo de entrenamiento", "0 / 1", "150 XP", 0.18f);
    }
    private void BuildLocker()
    {
        var page = NewPage("Locker");
        PageHeading(page, "CASILLERO", "Tu colección. Tu identidad.");
        var preview = Card("Locker preview", page, new Vector2(0.02f, 0.08f), new Vector2(0.37f, 0.82f));
        Label("Avatar", preview, "✦", 120, Purple, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.9f), TextAnchor.MiddleCenter);
        Label("Current skin", preview, equipped + "  /  ASPECTO ACTIVO", 14, White, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.22f), TextAnchor.MiddleCenter);
        var collection = Card("Locker collection", page, new Vector2(0.40f, 0.08f), new Vector2(0.98f, 0.82f));
        Label("Collection heading", collection, "ASPECTOS  •  " + owned.Count + " DESBLOQUEADOS", 15, Muted,
            new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.96f), TextAnchor.MiddleLeft);
        string[] names = { "NOVA", "PULSO", "VÉRTICE", "ECLIPSE" };
        for (int i = 0; i < names.Length; i++)
        {
            string item = names[i];
            int column = i % 2;
            int row = i / 2;
            var button = ButtonObject("Skin " + item, collection, owned.Contains(item) ? "✦\n" + item : "🔒\n" + item + "\nTIENDA",
                17, owned.Contains(item) ? White : Muted, i % 2 == 0 ? new Color32(38, 57, 91, 255) : new Color32(54, 43, 82, 255));
            var r = button.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.05f + column * 0.47f, 0.08f + (1 - row) * 0.35f);
            r.anchorMax = new Vector2(0.49f + column * 0.47f, 0.40f + (1 - row) * 0.35f);
            r.offsetMin = new Vector2(4, 4);
            r.offsetMax = new Vector2(-4, -4);
            button.onClick.AddListener(() =>
            {
                if (owned.Contains(item))
                {
                    equipped = item;
                    Notify(item + " equipado");
                    ShowPage(1);
                }
                else
                    Notify("Desbloquea " + item + " en la tienda");
            });
        }
    }
    private void BuildStore()
    {
        var page = NewPage("Store");
        PageHeading(page, "TIENDA", "Novedades de la rotación");
        string[] names = { "VÉRTICE", "ECLIPSE", "AURORA", "ÓRBITA" };
        int[] prices = { 800, 950, 1200, 650 };
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var card = Card("Store item " + names[i], page, new Vector2(0.02f + i * 0.245f, 0.10f), new Vector2(0.25f + i * 0.245f, 0.78f));
            Label("Item art", card, "✦", 72, i % 2 == 0 ? Cyan : Purple, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.9f), TextAnchor.MiddleCenter);
            Label("Item name", card, names[i], 18, White, new Vector2(0.08f, 0.27f), new Vector2(0.92f, 0.41f), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Label("Item rarity", card, "ASPECTO  •  ÉPICO", 11, Muted, new Vector2(0.08f, 0.19f), new Vector2(0.92f, 0.28f), TextAnchor.MiddleLeft);
            string itemName = names[i];
            int price = prices[i];
            var buy = ButtonObject("Buy " + itemName, card, owned.Contains(itemName) ? "ADQUIRIDO" : "◈  " + price, 14, Ink, Cyan);
            var br = buy.GetComponent<RectTransform>();
            br.anchorMin = new Vector2(0.08f, 0.06f);
            br.anchorMax = new Vector2(0.92f, 0.17f);
            br.offsetMin = Vector2.zero;
            br.offsetMax = Vector2.zero;
            buy.interactable = !owned.Contains(itemName);
            buy.onClick.AddListener(() => Purchase(itemName, price));
        }
        Label("Store note", page, "La tienda es una demostración local: no procesa pagos reales.", 12, Muted,
            new Vector2(0.02f, 0.01f), new Vector2(0.98f, 0.09f), TextAnchor.MiddleCenter);
    }
    private void BuildBattlePass()
    {
        var page = NewPage("Battle pass");
        PageHeading(page, "PASE DE BATALLA", "Juega, gana XP y reclama recompensas.");
        var progress = Card("Pass progress", page, new Vector2(0.02f, 0.69f), new Vector2(0.98f, 0.82f));
        Label("Level", progress, "NIVEL " + level, 17, White, new Vector2(0.03f, 0.2f), new Vector2(0.17f, 0.8f), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        var bar = Rect("XP bar", progress);
        bar.anchorMin = new Vector2(0.2f, 0.38f);
        bar.anchorMax = new Vector2(0.82f, 0.62f);
        bar.offsetMin = Vector2.zero;
        bar.offsetMax = Vector2.zero;
        Image(bar, PanelLight);
        var fill = Rect("XP fill", bar);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(Mathf.Clamp01(xp / 1000f), 1);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Image(fill, Cyan);
        Label("XP", progress, xp + " / 1000 XP", 13, Muted, new Vector2(0.84f, 0.2f), new Vector2(0.98f, 0.8f), TextAnchor.MiddleRight);
        string[] rewards = { "100 CRÉDITOS", "EMBLEMA: COMETA", "250 CRÉDITOS", "ESTELA: NEÓN", "ASPECTO: ORBITAL" };
        for (int i = 0; i < rewards.Length; i++)
        {
            int tier = i + 1;
            var card = Card("Tier " + tier, page, new Vector2(0.02f + i * 0.196f, 0.12f), new Vector2(0.20f + i * 0.196f, 0.62f));
            Label("Tier number", card, "NIVEL  " + (tier * 5), 13, Cyan, new Vector2(0.05f, 0.79f), new Vector2(0.95f, 0.93f), TextAnchor.MiddleCenter);
            Label("Reward icon", card, i % 2 == 0 ? "◈" : "✧", 54, i % 2 == 0 ? Cyan : Purple, new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.78f), TextAnchor.MiddleCenter);
            Label("Reward text", card, rewards[i], 12, White, new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.34f), TextAnchor.MiddleCenter);
            var claim = ButtonObject("Claim tier " + tier, card, claimedRewards.Contains(tier) ? "RECLAMADO" : tier * 5 <= level ? "RECLAMAR" : "BLOQUEADO",
                11, Ink, tier * 5 <= level ? Cyan : PanelLight);
            var r = claim.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.07f, 0.04f);
            r.anchorMax = new Vector2(0.93f, 0.15f);
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            claim.interactable = tier * 5 <= level && !claimedRewards.Contains(tier);
            claim.onClick.AddListener(() => ClaimReward(tier, rewards[tier - 1]));
        }
    }
    private void BuildStats()
    {
        var page = NewPage("Stats");
        PageHeading(page, "ESTADÍSTICAS", "Tu progreso en la temporada.");
        StatCard(page, 0, "PARTIDAS", "128", "TOTAL");
        StatCard(page, 1, "VICTORIAS", "24", "TOP 1");
        StatCard(page, 2, "ELIMINACIONES", "486", "TOTAL");
        StatCard(page, 3, "PRECISIÓN", "32.8%", "PROMEDIO");
        var note = Card("Stats note", page, new Vector2(0.02f, 0.1f), new Vector2(0.98f, 0.28f));
        Label("Stats footer", note, "RATIO K/D     2.14        •        MEJOR RACHA     5        •        TIEMPO JUGADO     42 H",
            16, Muted, new Vector2(0.04f, 0.2f), new Vector2(0.96f, 0.8f), TextAnchor.MiddleCenter);
    }
    private void StatCard(Transform parent, int index, string title, string value, string caption)
    {
        float left = 0.02f + index * 0.245f;
        var card = Card(title, parent, new Vector2(left, 0.42f), new Vector2(left + 0.225f, 0.78f));
        Label("Stat title", card, title, 13, Muted, new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.9f), TextAnchor.MiddleLeft);
        var number = Label("Stat value", card, value, 42, White, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.7f), TextAnchor.MiddleLeft);
        number.fontStyle = FontStyle.Bold;
        Label("Stat caption", card, caption, 12, Cyan, new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.28f), TextAnchor.MiddleLeft);
    }
    private void Mission(Transform parent, string title, string progress, string reward, float y)
    {
        var row = Rect("Mission " + title, parent);
        row.anchorMin = new Vector2(0.07f, y);
        row.anchorMax = new Vector2(0.93f, y + 0.17f);
        row.offsetMin = Vector2.zero;
        row.offsetMax = Vector2.zero;
        Image(row, PanelLight);
        Label("Mission title", row, title, 14, White, new Vector2(0.06f, 0.49f), new Vector2(0.95f, 0.94f), TextAnchor.MiddleLeft);
        Label("Mission progress", row, progress + "     •     " + reward, 12, Cyan, new Vector2(0.06f, 0.08f), new Vector2(0.95f, 0.48f), TextAnchor.MiddleLeft);
    }
    private void PageHeading(Transform page, string title, string subtitle)
    {
        var heading = Label("Page heading", page, title, 28, White, new Vector2(0.02f, 0.86f), new Vector2(0.75f, 0.98f), TextAnchor.MiddleLeft);
        heading.fontStyle = FontStyle.Bold;
        Label("Page subtitle", page, subtitle, 14, Muted, new Vector2(0.02f, 0.81f), new Vector2(0.75f, 0.88f), TextAnchor.MiddleLeft);
    }
    private Transform NewPage(string pageName)
    {
        var page = Rect(pageName, pageRoot);
        Stretch(page);
        pages.Add(page.gameObject);
        return page;
    }
    private void ShowPage(int index)
    {
        activeTab = Mathf.Clamp(index, 0, pages.Count - 1);
        for (int i = 0; i < pages.Count; i++)
            pages[i].SetActive(i == activeTab);
        for (int i = 0; i < tabButtons.Count; i++)
        {
            var label = tabButtons[i].GetComponentInChildren<Text>();
            label.color = i == activeTab ? Cyan : Muted;
            tabButtons[i].image.color = i == activeTab ? PanelLight : Color.clear;
        }
    }
    private void Purchase(string item, int price)
    {
        if (owned.Contains(item))
        {
            Notify("Ya tienes este artículo");
            return;
        }
        if (credits < price)
        {
            Notify("No tienes créditos suficientes");
            return;
        }
        credits -= price;
        owned.Add(item);
        UpdateWallet();
        Notify(item + " añadido a tu casillero");
        RebuildPages();
    }
    private void ClaimReward(int tier, string reward)
    {
        if (tier * 5 > level || !claimedRewards.Add(tier))
            return;
        if (tier == 1)
        {
            credits += 100;
            UpdateWallet();
        }
        else if (tier == 3)
        {
            credits += 250;
            UpdateWallet();
        }
        Notify("Recompensa reclamada: " + reward);
        RebuildPages();
    }
    private void RebuildPages()
    {
        foreach (var page in pages)
            Destroy(page);
        pages.Clear();
        BuildLobby();
        BuildLocker();
        BuildStore();
        BuildBattlePass();
        BuildStats();
        ShowPage(activeTab);
    }
    private void UpdateWallet()
    {
        if (creditsText != null)
            creditsText.text = "◈  " + credits;
    }
    private void Notify(string message)
    {
        toastText.text = message;
        toastText.gameObject.SetActive(true);
        toastUntil = Time.unscaledTime + 2.5f;
    }
    private RectTransform Card(string name, Transform parent, Vector2 min, Vector2 max, Color? color = null)
    {
        var card = Rect(name, parent);
        card.anchorMin = min;
        card.anchorMax = max;
        card.offsetMin = Vector2.zero;
        card.offsetMax = Vector2.zero;
        Image(card, color ?? Panel);
        return card;
    }
    private Button ButtonObject(string name, Transform parent, string text, int size, Color textColor, Color background)
    {
        var buttonObject = Rect(name, parent);
        var image = buttonObject.gameObject.AddComponent<Image>();
        image.color = background;
        var button = buttonObject.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var label = Label("Label", buttonObject, text, size, textColor, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
        return button;
    }
    private Text Label(string name, Transform parent, string value, int size, Color color, TextAnchor alignment)
    {
        return Label(name, parent, value, size, color, Vector2.zero, Vector2.one, alignment);
    }
    private Text Label(string name, Transform parent, string value, int size, Color color, Vector2 min, Vector2 max, TextAnchor alignment)
    {
        var textObject = Rect(name, parent);
        textObject.anchorMin = min;
        textObject.anchorMax = max;
        textObject.offsetMin = new Vector2(8, 4);
        textObject.offsetMax = new Vector2(-8, -4);
        var text = textObject.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }
    private RectTransform Rect(string name, Transform parent)
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        return item.GetComponent<RectTransform>();
    }
    private void Image(RectTransform target, Color color)
    {
        var image = target.GetComponent<Image>() ?? target.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = target.GetComponent<Button>() != null;
    }
    private void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
