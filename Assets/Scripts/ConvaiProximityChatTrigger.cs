using UnityEngine;
using TMPro;

/// <summary>
/// Controls the visibility of the Convai Chat Box based on the Player's proximity to the Convai lady.
/// The chat box stays completely hidden while the player is roaming the park,
/// and smoothly fades in only when approaching the conversation partner.
/// </summary>
public class ConvaiProximityChatTrigger : MonoBehaviour
{
    [Header("Target References")]
    [Tooltip("The Convai conversation partner (defaults to this Transform).")]
    public Transform conversationPartner;

    [Tooltip("The Player transform. If null, automatically located via 'Player' tag or Camera.")]
    public Transform playerTransform;

    [Tooltip("The CanvasGroup on the TranscriptUI_Chat GameObject.")]
    public CanvasGroup chatCanvasGroup;

    [Header("Proximity Settings")]
    [Tooltip("Distance in meters to trigger the chat box to appear.")]
    public float enterDistance = 4.0f;

    [Tooltip("Distance in meters at which the chat box disappears (hysteresis avoids flickering).")]
    public float exitDistance = 5.2f;

    [Tooltip("Fade in/out speed.")]
    public float fadeSpeed = 3.5f;

    [Header("Debug Status")]
    [SerializeField] private bool isPlayerNear = false;
    [SerializeField] private float currentDistance = 999f;

    private void Awake()
    {
        if (conversationPartner == null)
            conversationPartner = transform;

        // Auto-find Chat CanvasGroup if not assigned
        if (chatCanvasGroup == null)
        {
            var chatGo = GameObject.Find("TranscriptUI_Chat");
            if (chatGo != null)
                chatCanvasGroup = chatGo.GetComponent<CanvasGroup>();
        }
    }

    private void Start()
    {
        FindPlayer();

        // Start hidden so the chat box doesn't clutter the screen during park roaming
        if (chatCanvasGroup != null)
        {
            chatCanvasGroup.alpha = 0f;
            chatCanvasGroup.interactable = false;
            chatCanvasGroup.blocksRaycasts = false;
        }
    }

    private void Update()
    {
        if (playerTransform == null)
        {
            FindPlayer();
            if (playerTransform == null) return;
        }

        Vector3 partnerPos = conversationPartner != null ? conversationPartner.position : transform.position;
        Vector3 playerPos = playerTransform.position;

        // Calculate horizontal distance (ignoring vertical ground difference)
        Vector2 partner2D = new Vector2(partnerPos.x, partnerPos.z);
        Vector2 player2D = new Vector2(playerPos.x, playerPos.z);
        currentDistance = Vector2.Distance(partner2D, player2D);

        // Hysteresis proximity check
        if (!isPlayerNear && currentDistance <= enterDistance)
        {
            isPlayerNear = true;
        }
        else if (isPlayerNear && currentDistance > exitDistance)
        {
            isPlayerNear = false;

            // If player walks away while typing, clear input field focus
            var activeInputField = chatCanvasGroup ? chatCanvasGroup.GetComponentInChildren<TMP_InputField>() : null;
            if (activeInputField != null && activeInputField.isFocused)
            {
                activeInputField.DeactivateInputField();
            }
        }

        // Smoothly fade alpha towards target
        if (chatCanvasGroup != null)
        {
            float targetAlpha = isPlayerNear ? 1.0f : 0.0f;
            chatCanvasGroup.alpha = Mathf.MoveTowards(chatCanvasGroup.alpha, targetAlpha, Time.deltaTime * fadeSpeed);

            bool canInteract = chatCanvasGroup.alpha > 0.85f;
            chatCanvasGroup.interactable = canInteract;
            chatCanvasGroup.blocksRaycasts = canInteract;
        }
    }

    private void FindPlayer()
    {
        // 1. Try Player tag
        var playerGo = GameObject.FindWithTag("Player");
        if (playerGo != null)
        {
            // If it's a child anchor, check parent controller
            if (playerGo.transform.parent != null && playerGo.transform.parent.name.Contains("Controller"))
                playerTransform = playerGo.transform.parent;
            else
                playerTransform = playerGo.transform;
            return;
        }

        // 2. Try Invector controller by name
        var invectorGo = GameObject.Find("vBasicController_Male_02_v3_sf");
        if (invectorGo != null)
        {
            playerTransform = invectorGo.transform;
            return;
        }

        // 3. Fallback to Camera
        if (Camera.main != null)
        {
            playerTransform = Camera.main.transform;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = conversationPartner != null ? conversationPartner.position : transform.position;
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.4f);
        Gizmos.DrawWireSphere(center, enterDistance);

        Gizmos.color = new Color(0.9f, 0.3f, 0.2f, 0.25f);
        Gizmos.DrawWireSphere(center, exitDistance);
    }
}
