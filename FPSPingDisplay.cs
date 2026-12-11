using System.Collections;
using TMPro;
using UnityEngine;

public class FPSPingDisplay : MonoBehaviour
{
    [Header("UI")]
    public TextMeshProUGUI textLabel;

    [Header("Ping ICMP")]
    [Tooltip("Host o IP que se medirá. Puede diferir del ping real del servidor de juego.")]
    public string pingHost = "1.1.1.1";

    [Min(0.5f)]
    public float pingInterval = 2f;

    [Header("Actualización")]
    [Min(0.1f)]
    public float fpsRefreshInterval = 0.5f;

    [Range(2, 30)]
    public int pingSamples = 8;

    int frames;
    float elapsed;
    int currentFps;

    int currentPing = -1;
    readonly int[] pingHistory = new int[30];
    int pingHistoryCount;
    int pingHistoryIndex;

    void Awake()
    {
        if (textLabel == null)
            textLabel = GetComponent<TextMeshProUGUI>();

        if (textLabel == null)
            Debug.LogWarning("[FPSPingDisplay] Asigna el TextMeshProUGUI.", this);

        StartCoroutine(PingLoop());
        RefreshLabel();
    }

    void Update()
    {
        frames++;
        elapsed += Time.unscaledDeltaTime;

        if (elapsed >= fpsRefreshInterval)
        {
            currentFps = Mathf.RoundToInt(frames / elapsed);
            frames = 0;
            elapsed = 0f;
            RefreshLabel();
        }
    }

    IEnumerator PingLoop()
    {
        while (true)
        {
            if (!string.IsNullOrWhiteSpace(pingHost))
            {
                Ping ping = null;

                try
                {
                    ping = new Ping(pingHost);
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning(
                        "[FPSPingDisplay] No se pudo iniciar el ping: " +
                        exception.Message,
                        this);
                }

                if (ping != null)
                {
                    while (!ping.isDone)
                        yield return null;

                    if (ping.time >= 0)
                    {
                        currentPing = ping.time;
                        AddPingSample(ping.time);
                        RefreshLabel();
                    }
                }
            }

            yield return new WaitForSecondsRealtime(
                Mathf.Max(0.5f, pingInterval));
        }
    }

    void AddPingSample(int value)
    {
        int capacity = Mathf.Clamp(pingSamples, 2, pingHistory.Length);

        pingHistory[pingHistoryIndex] = value;
        pingHistoryIndex = (pingHistoryIndex + 1) % capacity;
        pingHistoryCount = Mathf.Min(pingHistoryCount + 1, capacity);
    }

    int GetAveragePing()
    {
        if (pingHistoryCount == 0)
            return -1;

        int total = 0;
        for (int i = 0; i < pingHistoryCount; i++)
            total += pingHistory[i];

        return Mathf.RoundToInt(total / (float)pingHistoryCount);
    }

    void RefreshLabel()
    {
        if (textLabel == null)
            return;

        string pingText = currentPing >= 0
            ? currentPing.ToString("00")
            : "--";

        int average = GetAveragePing();
        string averageText = average >= 0
            ? average.ToString("00")
            : "--";

        textLabel.text = currentFps + " FPS[" +
                         pingText + "|" +
                         averageText + "]";
    }
}