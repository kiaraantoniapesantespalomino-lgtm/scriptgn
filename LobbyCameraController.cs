using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyCameraController : MonoBehaviour
{
    [Header("Cámaras")]
    [SerializeField] private Camera lobbyCamera;
    [SerializeField] private Camera shopLockerCamera;

    [Header("Botones de navegación")]
    [SerializeField] private Button lobbyButton;
    [SerializeField] private Button lockerButton;
    [SerializeField] private Button shopButton;

    [Header("Paneles de contenido (opcionales)")]
    [SerializeField] private GameObject lobbyContent;
    [SerializeField] private GameObject lockerContent;
    [SerializeField] private GameObject shopContent;

    private void OnEnable()
    {
        if (lobbyButton != null)
            lobbyButton.onClick.AddListener(ShowLobby);
        if (lockerButton != null)
            lockerButton.onClick.AddListener(ShowLocker);
        if (shopButton != null)
            shopButton.onClick.AddListener(ShowShop);
    }

    private void Start()
    {
        if (!ValidateReferences())
        {
            enabled = false;
            return;
        }

        ShowLobby();
    }

    private void OnDisable()
    {
        if (lobbyButton != null)
            lobbyButton.onClick.RemoveListener(ShowLobby);
        if (lockerButton != null)
            lockerButton.onClick.RemoveListener(ShowLocker);
        if (shopButton != null)
            shopButton.onClick.RemoveListener(ShowShop);
    }

    public void ShowLobby()
    {
        SetView(lobbyCamera, lobbyContent, true);
    }

    public void ShowLocker()
    {
        SetView(shopLockerCamera, lockerContent, false);
    }

    public void ShowShop()
    {
        SetView(shopLockerCamera, shopContent, false);
    }

    private void SetView(Camera activeCamera, GameObject activeContent, bool isLobby)
    {
        if (lobbyCamera == null || shopLockerCamera == null)
            return;

        SetCameraEnabled(lobbyCamera, isLobby);
        SetCameraEnabled(shopLockerCamera, !isLobby);

        if (lobbyContent != null)
            lobbyContent.SetActive(isLobby);
        if (lockerContent != null)
            lockerContent.SetActive(!isLobby && activeContent == lockerContent);
        if (shopContent != null)
            shopContent.SetActive(!isLobby && activeContent == shopContent);
    }

    private void SetCameraEnabled(Camera target, bool value)
    {
        target.enabled = value;

        var audioListener = target.GetComponent<AudioListener>();
        if (audioListener != null)
            audioListener.enabled = value;
    }

    private bool ValidateReferences()
    {
        bool valid = true;

        if (lobbyCamera == null)
        {
            Debug.LogError("LobbyCameraController: asigna la cámara principal del lobby.", this);
            valid = false;
        }
        if (shopLockerCamera == null)
        {
            Debug.LogError("LobbyCameraController: asigna la cámara compartida de Tienda/Casillero.", this);
            valid = false;
        }
        if (lobbyCamera != null && lobbyCamera == shopLockerCamera)
        {
            Debug.LogError("LobbyCameraController: las cámaras del lobby y Tienda/Casillero deben ser distintas.", this);
            valid = false;
        }
        if (lobbyButton == null)
        {
            Debug.LogError("LobbyCameraController: asigna el botón Lobby/Play.", this);
            valid = false;
        }
        if (lockerButton == null)
        {
            Debug.LogError("LobbyCameraController: asigna el botón Casillero.", this);
            valid = false;
        }
        if (shopButton == null)
        {
            Debug.LogError("LobbyCameraController: asigna el botón Tienda.", this);
            valid = false;
        }

        return valid;
    }
}
