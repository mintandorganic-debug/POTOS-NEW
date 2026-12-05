using System.Collections;
using TMPro;
using UnityEngine;

public class HudController : MonoBehaviour
{
    public static HudController Instance { get; private set; }

    [SerializeField] private TMP_Text hintText;
    [SerializeField] private CardInfoPanel cardInfoPanel;
    [SerializeField] private TMP_Text defenseTimerText;
    [Header("Player Chips")]
    [SerializeField] private TMP_Text playerChipsText;

    private Player displayedPlayer;
    private Coroutine defenseTimerCoroutine;

    private void Awake()
    {
        GameLog.Write(
            "HudController",
            $"Awake hintText={(hintText != null ? hintText.name : "NULL")} cardInfoPanel={(cardInfoPanel != null ? cardInfoPanel.name : "NULL")} defenseTimerText={(defenseTimerText != null ? defenseTimerText.name : "NULL")} existingInstance={(Instance != null ? Instance.name : "NULL")}");

        // HudController belongs to the local scene, not to a networked Player.
        // Register it in Awake so TargetRpc calls can use it on every client,
        // even when the RPC arrives before Start().
        if (Instance != null && Instance != this)
        {
            GameLog.Write(
                "HudController",
                $"Awake duplicate HudController destroyed duplicate={name}");

            Destroy(gameObject);
            return;
        }

        Instance = this;

        HideDefenseTimer();
        HidePlayerChips();
    }

    private void OnDestroy()
    {
        GameLog.Write(
            "HudController",
            $"OnDestroy isCurrentInstance={Instance == this}");

        if (Instance == this)
            Instance = null;
    }

    // =========================================================
    // HINT
    // =========================================================

    public void SetHint(
        string text)
    {
        GameLog.Write(
            "HudController",
            $"SetHint text={(text ?? "NULL")} hintText={(hintText != null ? hintText.name : "NULL")}");

        if (hintText == null)
        {
            GameLog.Write(
                "HudController",
                "SetHint skipped: hintText is not assigned");

            return;
        }

        bool show =
            !string.IsNullOrEmpty(text);

        hintText.gameObject.SetActive(
            show);

        hintText.text =
            show
                ? text
                : string.Empty;
    }

    // =========================================================
    // CARD INFO
    // =========================================================

    public void ShowCardInfo(
        CardData data)
    {
        GameLog.Write(
            "HudController",
            $"ShowCardInfo card={(data != null ? data.name : "NULL")} panel={(cardInfoPanel != null ? cardInfoPanel.name : "NULL")}");

        if (cardInfoPanel == null)
        {
            GameLog.Write(
                "HudController",
                "ShowCardInfo failed: CardInfoPanel is not assigned");

            Debug.LogError(
                "HudController: CardInfoPanel is not assigned.",
                this);

            return;
        }

        cardInfoPanel.Show(data);
    }

    public void HideCardInfo()
    {
        GameLog.Write(
            "HudController",
            $"HideCardInfo panel={(cardInfoPanel != null ? cardInfoPanel.name : "NULL")}");

        if (cardInfoPanel == null)
        {
            GameLog.Write(
                "HudController",
                "HideCardInfo skipped: CardInfoPanel is not assigned");

            return;
        }

        cardInfoPanel.Hide();
    }

    // =========================================================
    // PLAYER CHIPS
    // =========================================================

    public void ShowPlayerChips(PlayerInteractable target)
    {
        GameLog.Write(
            "HudController",
            $"ShowPlayerChips target={(target != null ? target.name : "NULL")} text={(playerChipsText != null ? playerChipsText.name : "NULL")}");

        displayedPlayer = target != null
            ? target.GetComponentInParent<Player>()
            : null;

        PlayerBank bank = displayedPlayer != null
            ? displayedPlayer.GetComponentInChildren<PlayerBank>()
            : null;

        if (playerChipsText == null)
            return;

        if (bank == null)
        {
            HidePlayerChips();
            return;
        }

        playerChipsText.text =
            bank.GetTotalChipValue().ToString();

        playerChipsText.gameObject.SetActive(true);
    }

    public void HidePlayerChips()
    {
        GameLog.Write(
            "HudController",
            $"HidePlayerChips text={(playerChipsText != null ? playerChipsText.name : "NULL")}");

        displayedPlayer = null;

        if (playerChipsText == null)
            return;

        playerChipsText.text = string.Empty;
        playerChipsText.gameObject.SetActive(false);
    }
    // =========================================================
    // DEFENSE TIMER
    // =========================================================

    public void ShowDefenseTimer(float time)
    {
        if (defenseTimerCoroutine != null)
            StopCoroutine(defenseTimerCoroutine);

        defenseTimerCoroutine = StartCoroutine(DefenseTimerRoutine(time));
    }

    private IEnumerator DefenseTimerRoutine(float time)
    {
        defenseTimerText?.gameObject.SetActive(true);

        while (time > 0f)
        {
            SetDefenseTimer(time);
            time -= Time.unscaledDeltaTime;
            yield return null;
        }

        defenseTimerCoroutine = null;
        HideDefenseTimer();
    }

    public void SetDefenseTimer(
        float time)
    {
        if (defenseTimerText == null)
            return;

        time =
            Mathf.Max(
                0f,
                time);

        defenseTimerText.text =
            Mathf.CeilToInt(
                time).ToString();
    }

    public void HideDefenseTimer()
    {
        if (defenseTimerCoroutine != null)
        {
            StopCoroutine(defenseTimerCoroutine);
            defenseTimerCoroutine = null;
        }

        GameLog.Write(
            "HudController",
            $"HideDefenseTimer defenseTimerText={(defenseTimerText != null ? defenseTimerText.name : "NULL")}");

        if (defenseTimerText == null)
        {
            GameLog.Write(
                "HudController",
                "HideDefenseTimer skipped: defenseTimerText is not assigned");

            return;
        }

        defenseTimerText.text =
            string.Empty;

        defenseTimerText.gameObject.SetActive(
            false);
    }
}
