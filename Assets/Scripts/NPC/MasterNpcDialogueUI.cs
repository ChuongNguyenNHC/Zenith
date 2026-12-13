using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ink & Ember dialogue window for Master NPC (Sư phụ) with two main choices:
/// 1. Học skill
/// 2. Nâng phụ kiện
/// </summary>
public class MasterNpcDialogueUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    private static bool externalSubPanelOpen;

    public static bool IsAnySubPanelOpen => AccessoryUpgradeUI.IsOpen || externalSubPanelOpen;

    public static void SetExternalSubPanelOpen(bool open)
    {
        externalSubPanelOpen = open;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticFlags()
    {
        IsOpen = false;
        externalSubPanelOpen = false;
    }

    [Header("Dialogue Content")]
    [SerializeField] private string speakerName = "SƯ PHỤ";
    [TextArea(2, 4)]
    [SerializeField] private string greetingLine =
        "Võ đạo vô biên, tâm tĩnh thì chiêu mới sắc. Hôm nay con đến tìm ta để lĩnh hội võ học hay tôi luyện phụ kiện?";
    [SerializeField] private string skillOptionLabel = "Học skill";
    [SerializeField] private string accessoryOptionLabel = "Nâng phụ kiện";

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite panelBevelSprite;
    [SerializeField] private Sprite skewFrameSprite;
    [SerializeField] private Sprite skewMaskSprite;
    [SerializeField] private Sprite brushDividerSprite;
    [SerializeField] private Sprite sealVermilionSprite;
    [SerializeField] private Sprite keycapSprite;

    public event Action OnLearnSkillSelected;
    public event Action OnUpgradeAccessorySelected;
    public event Action OnDialogueClosed;

    // Ink & Ember Design Tokens
    private static readonly Color InkObsidian = ZenithInkTheme.ObsidianPanel;
    private static readonly Color SlateSurface = ZenithInkTheme.ObsidianSlot;
    private static readonly Color BoneIvory = ZenithInkTheme.BoneIvory;
    private static readonly Color AshMuted = ZenithInkTheme.AshMuted;
    private static readonly Color VermilionEmber = ZenithInkTheme.Vermilion;
    private static readonly Color SoftRim = new Color(ZenithInkTheme.SoftBone.r, ZenithInkTheme.SoftBone.g, ZenithInkTheme.SoftBone.b, 0.45f);

    private MasterNpcInteractable npcInteractable;

    private Canvas dialogueCanvas;
    private CanvasGroup dialogueGroup;
    private RectTransform panelRect;
    private TMP_Text speakerText;
    private TMP_Text bodyText;
    private GameObject choicesRow;
    private GameObject subBackRow;

    private Button skillButton;
    private Button accessoryButton;
    private Button storyButton;
    private Button backButton;
    private TMP_Text skillButtonLabel;
    private TMP_Text accessoryButtonLabel;
    private TMP_Text storyButtonLabel;
    private TMP_Text backButtonLabel;
    private TMP_Text storyContinueHintText;

    private Coroutine animRoutine;
    private Coroutine typewriterRoutine;
    private string fullLine;
    private bool inSubResponse;
    private int activeSubMode;
    private bool inStorySequence;
    private int storyPageIndex;
    private string[] activeStoryKeys;
    private bool pendingOpeningGift;
    private float openedAtUnscaledTime;

    public bool IsInStorySequence => inStorySequence;

    public void ConfigureAssets(
        TMP_FontAsset headerFontAsset,
        TMP_FontAsset bodyFontAsset,
        Sprite panelBevel,
        Sprite skewFrame,
        Sprite skewMask,
        Sprite brushDivider,
        Sprite sealVermilion,
        Sprite keycap)
    {
        headerFont = headerFontAsset;
        bodyFont = bodyFontAsset;
        panelBevelSprite = panelBevel;
        skewFrameSprite = skewFrame;
        skewMaskSprite = skewMask;
        brushDividerSprite = brushDivider;
        sealVermilionSprite = sealVermilion;
        keycapSprite = keycap;
    }

    private void Awake()
    {
        npcInteractable = GetComponent<MasterNpcInteractable>();
        EnsureDialogueUI();
        SetDialogueVisibleImmediate(false);
    }

    private void OnEnable()
    {
        if (npcInteractable == null)
        {
            npcInteractable = GetComponent<MasterNpcInteractable>();
        }
        if (npcInteractable != null)
        {
            npcInteractable.OnInteractRequested += HandleInteractRequested;
        }
        LocalizationService.OnLanguageChanged += RefreshLocalizedTexts;
        RefreshLocalizedTexts();
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshLocalizedTexts;
        if (npcInteractable != null)
        {
            npcInteractable.OnInteractRequested -= HandleInteractRequested;
        }
        if (IsOpen)
        {
            ForceCloseImmediate();
        }
    }

    private void OnDestroy()
    {
        if (IsOpen)
        {
            IsOpen = false;
        }
        externalSubPanelOpen = false;
    }

    private void Update()
    {
        if (!IsOpen || IsAnySubPanelOpen) return;
        if (Keyboard.current == null) return;

        // Avoid closing on the same frame E opened the dialogue
        if (Time.unscaledTime - openedAtUnscaledTime < 0.08f) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (inStorySequence)
            {
                CloseDialogue();
            }
            else if (inSubResponse)
            {
                ShowMainChoices();
            }
            else
            {
                CloseDialogue();
            }
            return;
        }

        if (inStorySequence)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame ||
                Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
                Keyboard.current.eKey.wasPressedThisFrame)
            {
                AdvanceStoryOrComplete();
            }
            return;
        }

        if (!inSubResponse)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame)
            {
                SelectLearnSkill();
            }
            else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame)
            {
                SelectUpgradeAccessory();
            }
            else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame)
            {
                SelectAskStory();
            }
        }
        else if (Keyboard.current.backspaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
        {
            ShowMainChoices();
        }
    }

    private void HandleInteractRequested()
    {
        if (IsOpen || PauseMenuController.IsPaused) return;
        OpenDialogue();
    }

    public void OpenDialogue()
    {
        if (IsOpen) return;
        EnsureDialogueUI();
        RefreshLocalizedTexts();

        IsOpen = true;
        openedAtUnscaledTime = Time.unscaledTime;

        if (npcInteractable != null)
        {
            npcInteractable.SetInteractionSuppressed(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Activate canvas BEFORE setting dialogue text so TMP ForceMeshUpdate populates characterCount on first open
        dialogueCanvas.gameObject.SetActive(true);
        dialogueGroup.interactable = true;
        dialogueGroup.blocksRaycasts = true;

        bool isStage1 = string.Equals(SceneManager.GetActiveScene().name, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase);
        if (isStage1 && !ZenithProgressionState.HasSpokenToMasterStory)
        {
            StartStorySequence(new[] { "npcStoryPage1", "npcStoryPage2", "npcStoryPage3", "npcStoryPage4" }, rewardOpeningGift: true);
        }
        else
        {
            ShowMainChoices(playClick: false);
        }

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimatePanel(open: true));
    }

    public void CloseDialogue()
    {
        if (!IsOpen) return;
        IsOpen = false;
        inStorySequence = false;
        activeStoryKeys = null;
        pendingOpeningGift = false;
        if (storyContinueHintText != null) storyContinueHintText.gameObject.SetActive(false);
        UIAudioHooks.Play(UISound.PauseOpen);

        if (typewriterRoutine != null)
        {
            StopCoroutine(typewriterRoutine);
            typewriterRoutine = null;
        }

        if (npcInteractable != null)
        {
            npcInteractable.SetInteractionSuppressed(false);
        }

        if (!PauseMenuController.IsPaused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        dialogueGroup.interactable = false;
        dialogueGroup.blocksRaycasts = false;

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimatePanel(open: false));

        OnDialogueClosed?.Invoke();
    }

    public void HideTemporarilyForSubPanel()
    {
        if (!IsOpen) return;
        if (typewriterRoutine != null)
        {
            StopCoroutine(typewriterRoutine);
            typewriterRoutine = null;
        }
        if (animRoutine != null)
        {
            StopCoroutine(animRoutine);
            animRoutine = null;
        }
        if (dialogueGroup != null)
        {
            dialogueGroup.interactable = false;
            dialogueGroup.blocksRaycasts = false;
            dialogueGroup.alpha = 0f;
        }
        if (dialogueCanvas != null)
        {
            dialogueCanvas.gameObject.SetActive(false);
        }
    }

    public void RestoreFromSubPanel()
    {
        if (!IsOpen) return;
        EnsureDialogueUI();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        dialogueCanvas.gameObject.SetActive(true);
        dialogueGroup.interactable = true;
        dialogueGroup.blocksRaycasts = true;
        dialogueGroup.alpha = 1f;
        ShowMainChoices(playClick: false);
    }

    private void ForceCloseImmediate()
    {
        IsOpen = false;
        inStorySequence = false;
        activeStoryKeys = null;
        pendingOpeningGift = false;
        if (npcInteractable != null)
        {
            npcInteractable.SetInteractionSuppressed(false);
        }
        if (!PauseMenuController.IsPaused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        SetDialogueVisibleImmediate(false);
    }

    private void ShowMainChoices(bool playClick = true)
    {
        if (playClick) UIAudioHooks.Play(UISound.Back);
        inStorySequence = false;
        activeStoryKeys = null;
        inSubResponse = false;
        activeSubMode = 0;

        if (choicesRow != null) choicesRow.SetActive(true);
        if (subBackRow != null) subBackRow.SetActive(false);
        if (storyContinueHintText != null) storyContinueHintText.gameObject.SetActive(false);

        RefreshLocalizedTexts();
        SetDialogueText(GetDialogueLineForMode(0));
    }

    private void SelectLearnSkill()
    {
        UIAudioHooks.Play(UISound.Confirm);
        inStorySequence = false;
        inSubResponse = true;
        activeSubMode = 1;

        if (choicesRow != null) choicesRow.SetActive(false);
        if (subBackRow != null) subBackRow.SetActive(true);
        if (storyContinueHintText != null) storyContinueHintText.gameObject.SetActive(false);

        SetDialogueText(GetDialogueLineForMode(1));
        OnLearnSkillSelected?.Invoke();
    }

    private void SelectUpgradeAccessory()
    {
        UIAudioHooks.Play(UISound.Confirm);
        inStorySequence = false;
        inSubResponse = true;
        activeSubMode = 2;

        if (choicesRow != null) choicesRow.SetActive(false);
        if (subBackRow != null) subBackRow.SetActive(true);
        if (storyContinueHintText != null) storyContinueHintText.gameObject.SetActive(false);

        SetDialogueText(GetDialogueLineForMode(2));
        OnUpgradeAccessorySelected?.Invoke();
    }

    public void SelectAskStory()
    {
        UIAudioHooks.Play(UISound.Confirm);
        if (!ZenithProgressionState.HasSpokenToMasterStory)
        {
            StartStorySequence(new[] { "npcStoryPage1", "npcStoryPage2", "npcStoryPage3", "npcStoryPage4" }, rewardOpeningGift: true);
            return;
        }

        string guidanceKey;
        if (ZenithProgressionState.HasDefeatedLavaBoss)
        {
            guidanceKey = "npcGuidanceAfterBoss";
        }
        else if (PlayerInventoryService.OwnedAccessoryCount > 0 && PlayerInventoryService.EquippedCount <= 0)
        {
            guidanceKey = "npcGuidanceNeedEquip";
        }
        else if (PlayerInventoryService.OpenedChestCount <= 0)
        {
            guidanceKey = "npcGuidanceNeedChest";
        }
        else
        {
            guidanceKey = "npcGuidanceReadyBoss";
        }

        StartStorySequence(new[] { guidanceKey }, rewardOpeningGift: false);
    }

    private void StartStorySequence(string[] keys, bool rewardOpeningGift)
    {
        activeStoryKeys = keys;
        storyPageIndex = 0;
        inStorySequence = true;
        inSubResponse = false;
        activeSubMode = 0;
        pendingOpeningGift = rewardOpeningGift;

        if (choicesRow != null) choicesRow.SetActive(false);
        if (subBackRow != null) subBackRow.SetActive(false);
        if (storyContinueHintText != null)
        {
            storyContinueHintText.gameObject.SetActive(true);
            storyContinueHintText.text = LocalizationService.TryGet("npcStoryContinueHint", out string hint)
                ? hint
                : "[Space / Click] Tiếp tục";
        }

        DisplayCurrentStoryPage();
    }

    private void DisplayCurrentStoryPage()
    {
        if (activeStoryKeys == null || storyPageIndex < 0 || storyPageIndex >= activeStoryKeys.Length)
        {
            CompleteStorySequence();
            return;
        }
        string line = LocalizationService.Get(activeStoryKeys[storyPageIndex]);
        SetDialogueText(line);
    }

    public void AdvanceStoryOrComplete()
    {
        if (!inStorySequence) return;

        // Finish typing current line immediately if still animating typewriter
        if (typewriterRoutine != null && bodyText != null)
        {
            StopCoroutine(typewriterRoutine);
            typewriterRoutine = null;
            bodyText.text = fullLine ?? string.Empty;
            bodyText.maxVisibleCharacters = int.MaxValue;
            return;
        }

        UIAudioHooks.Play(UISound.Click);
        storyPageIndex++;
        if (activeStoryKeys != null && storyPageIndex < activeStoryKeys.Length)
        {
            DisplayCurrentStoryPage();
        }
        else
        {
            CompleteStorySequence();
        }
    }

    private void CompleteStorySequence()
    {
        bool grantOpeningGift = pendingOpeningGift;
        pendingOpeningGift = false;
        inStorySequence = false;
        activeStoryKeys = null;

        if (grantOpeningGift)
        {
            ZenithProgressionState.MarkSpokenToMasterStory();
            var jade = PlayerInventoryService.FindAccessory("jade_pendant");
            if (jade == null || !jade.isOwned)
            {
                PlayerInventoryService.GrantLoot(
                    new LootPayload { unlockAccessoryId = "jade_pendant", gold = 150, stoneTier1 = 2 },
                    LocalizationService.TryGet("npcMasterSpeaker", out string sp) ? sp : "SƯ PHỤ",
                    ChestTier.Rare);
            }
        }

        ShowMainChoices(playClick: false);
    }

    private string GetDialogueLineForMode(int mode)
    {
        return mode switch
        {
            1 => LocalizationService.TryGet("npcLearnSkillLine", out string sl)
                ? sl
                : "Chiêu thức không chỉ nằm ở sức mạnh, mà ở nhịp thở và thời điểm. Con hãy chọn môn võ muốn lĩnh hội.",
            2 => LocalizationService.TryGet("npcUpgradeRelicLine", out string ul)
                ? ul
                : "Ngọc bội, hộ uyển hay ấn ký đều ẩn chứa linh khí. Hãy đưa phụ kiện của con đây, ta sẽ giúp tôi luyện thêm uy lực.",
            _ => LocalizationService.TryGet("npcGreeting", out string gr) ? gr : greetingLine
        };
    }

    private void RefreshLocalizedTexts()
    {
        if (speakerText != null)
        {
            speakerText.text = LocalizationService.TryGet("npcMasterSpeaker", out string locSpeaker) ? locSpeaker : speakerName;
        }
        if (skillButtonLabel != null)
        {
            skillButtonLabel.text = LocalizationService.TryGet("npcLearnSkill", out string locSkill) ? locSkill : skillOptionLabel;
        }
        if (accessoryButtonLabel != null)
        {
            accessoryButtonLabel.text = LocalizationService.TryGet("npcUpgradeRelic", out string locRelic) ? locRelic : accessoryOptionLabel;
        }
        if (storyButtonLabel != null)
        {
            storyButtonLabel.text = LocalizationService.TryGet("npcAskStory", out string locStory) ? locStory : "Hỏi chuyện Thiên Đỉnh";
        }
        if (storyContinueHintText != null)
        {
            storyContinueHintText.text = LocalizationService.TryGet("npcStoryContinueHint", out string locHint)
                ? locHint
                : "[Space / Click] Tiếp tục   ·   [Esc] Đóng";
        }
        if (backButtonLabel != null)
        {
            backButtonLabel.text = LocalizationService.TryGet("npcBack", out string locBack) ? locBack : "Quay lại";
        }
        if (IsOpen && bodyText != null && !inStorySequence)
        {
            string updated = GetDialogueLineForMode(activeSubMode);
            if (!string.Equals(fullLine, updated, StringComparison.Ordinal))
            {
                fullLine = updated;
                if (typewriterRoutine != null)
                {
                    StopCoroutine(typewriterRoutine);
                    typewriterRoutine = null;
                }
                bodyText.text = updated;
                bodyText.maxVisibleCharacters = int.MaxValue;
            }
        }
        else if (IsOpen && bodyText != null && inStorySequence && activeStoryKeys != null &&
                 storyPageIndex >= 0 && storyPageIndex < activeStoryKeys.Length)
        {
            string updated = LocalizationService.Get(activeStoryKeys[storyPageIndex]);
            if (!string.Equals(fullLine, updated, StringComparison.Ordinal))
            {
                fullLine = updated;
                if (typewriterRoutine != null)
                {
                    StopCoroutine(typewriterRoutine);
                    typewriterRoutine = null;
                }
                bodyText.text = updated;
                bodyText.maxVisibleCharacters = int.MaxValue;
            }
        }
    }

    private void SetDialogueText(string line)
    {
        fullLine = line ?? string.Empty;
        if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);
        typewriterRoutine = StartCoroutine(TypeLineRoutine(fullLine));
    }

    private IEnumerator TypeLineRoutine(string line)
    {
        if (bodyText == null) yield break;

        bodyText.text = line;
        bodyText.maxVisibleCharacters = int.MaxValue;
        Canvas.ForceUpdateCanvases();
        bodyText.ForceMeshUpdate(true, true);

        int total = bodyText.textInfo.characterCount;
        if (total <= 0)
        {
            yield return null;
            bodyText.ForceMeshUpdate(true, true);
            total = bodyText.textInfo.characterCount;
        }

        if (total <= 0)
        {
            bodyText.maxVisibleCharacters = int.MaxValue;
            typewriterRoutine = null;
            yield break;
        }

        bodyText.maxVisibleCharacters = 0;
        float elapsed = 0f;
        const float charsPerSecond = 65f;

        while (bodyText.maxVisibleCharacters < total)
        {
            elapsed += Time.unscaledDeltaTime;
            bodyText.maxVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt(elapsed * charsPerSecond), 0, total);
            yield return null;
        }

        bodyText.maxVisibleCharacters = int.MaxValue;
        typewriterRoutine = null;
    }

    private IEnumerator AnimatePanel(bool open)
    {
        float from = open ? 0f : dialogueGroup.alpha;
        float target = open ? 1f : 0f;
        Vector2 openPos = new Vector2(0f, 48f);
        Vector2 closedPos = new Vector2(0f, 20f);

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.20f)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            dialogueGroup.alpha = Mathf.Lerp(from, target, eased);
            if (panelRect != null)
            {
                panelRect.anchoredPosition = open
                    ? Vector2.Lerp(closedPos, openPos, eased)
                    : Vector2.Lerp(openPos, closedPos, eased);
            }
            yield return null;
        }

        dialogueGroup.alpha = target;
        if (panelRect != null)
        {
            panelRect.anchoredPosition = open ? openPos : closedPos;
        }
        if (!open)
        {
            dialogueCanvas.gameObject.SetActive(false);
        }
    }

    private void SetDialogueVisibleImmediate(bool visible)
    {
        if (dialogueGroup != null)
        {
            dialogueGroup.alpha = visible ? 1f : 0f;
            dialogueGroup.interactable = visible;
            dialogueGroup.blocksRaycasts = visible;
        }
        if (dialogueCanvas != null)
        {
            dialogueCanvas.gameObject.SetActive(visible);
        }
    }

    private void EnsureDialogueUI()
    {
        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        if (panelBevelSprite == null) panelBevelSprite = ZenithInkTheme.GetInkCardSprite();
        if (brushDividerSprite == null) brushDividerSprite = ZenithInkTheme.GetBrushDividerSprite();
        if (keycapSprite == null) keycapSprite = ZenithInkTheme.GetInkCardSprite();
        if (skewMaskSprite == null) skewMaskSprite = ZenithInkTheme.GetInkCardSprite();
        if (skewFrameSprite == null) skewFrameSprite = ZenithInkTheme.GetInkCardSprite();

        Transform existing = transform.Find("SuFuDialogueCanvas");
        if (existing != null)
        {
            dialogueCanvas = existing.GetComponent<Canvas>();
            dialogueGroup = existing.GetComponent<CanvasGroup>();
            panelRect = existing.Find("DialoguePanel") as RectTransform;
            speakerText = existing.Find("DialoguePanel/Header/SpeakerName")?.GetComponent<TMP_Text>();
            bodyText = existing.Find("DialoguePanel/BodyText")?.GetComponent<TMP_Text>();
            if (speakerText != null && headerFont != null) speakerText.font = headerFont;
            if (bodyText != null && bodyFont != null) bodyText.font = bodyFont;
            choicesRow = existing.Find("DialoguePanel/ChoicesRow")?.gameObject;
            subBackRow = existing.Find("DialoguePanel/SubBackRow")?.gameObject;
            if (choicesRow != null && choicesRow.transform is RectTransform existingChoicesRt)
            {
                existingChoicesRt.sizeDelta = new Vector2(Mathf.Max(420f, existingChoicesRt.sizeDelta.x), 172f);
                if (skillButtonLabel == null) skillButtonLabel = existingChoicesRt.Find("BtnLearnSkill/Label")?.GetComponent<TMP_Text>();
                if (accessoryButtonLabel == null) accessoryButtonLabel = existingChoicesRt.Find("BtnUpgradeAccessory/Label")?.GetComponent<TMP_Text>();
                if (storyButton == null)
                {
                    var existingStoryTr = existingChoicesRt.Find("BtnAskStory");
                    if (existingStoryTr != null)
                    {
                        storyButton = existingStoryTr.GetComponent<Button>();
                        storyButtonLabel = existingStoryTr.Find("Label")?.GetComponent<TMP_Text>();
                    }
                    else
                    {
                        string storyLabel = LocalizationService.TryGet("dlgOptStory", out string locStory) ? locStory : "Hỏi chuyện Thiên Đỉnh";
                        storyButton = CreateOptionButton("BtnAskStory", existingChoicesRt, "3", storyLabel, new Vector2(420f, 50f), SelectAskStory, out storyButtonLabel);
                    }
                }
            }
            if (subBackRow != null && backButtonLabel == null)
            {
                backButtonLabel = subBackRow.transform.Find("BtnBack/Label")?.GetComponent<TMP_Text>();
            }
            if (panelRect != null)
            {
                EnsureStoryHintAndPanelClick(panelRect);
            }
            return;
        }

        GameObject canvasObj = new GameObject("SuFuDialogueCanvas");
        canvasObj.transform.SetParent(transform, false);

        dialogueCanvas = canvasObj.AddComponent<Canvas>();
        dialogueCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        dialogueCanvas.sortingOrder = 40;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        dialogueGroup = canvasObj.AddComponent<CanvasGroup>();
        dialogueGroup.alpha = 0f;
        dialogueGroup.interactable = false;
        dialogueGroup.blocksRaycasts = false;

        // Subtle bottom gradient scrim so dialogue pops cleanly
        GameObject scrimObj = CreateUi("BottomScrim", canvasObj.GetComponent<RectTransform>());
        RectTransform scrimRect = scrimObj.GetComponent<RectTransform>();
        scrimRect.anchorMin = new Vector2(0f, 0f);
        scrimRect.anchorMax = new Vector2(1f, 0.42f);
        scrimRect.offsetMin = Vector2.zero;
        scrimRect.offsetMax = Vector2.zero;
        Image scrimImg = scrimObj.AddComponent<Image>();
        scrimImg.color = new Color(0.02f, 0.02f, 0.03f, 0.52f);
        scrimImg.raycastTarget = false;

        // Main Beveled Panel
        GameObject panelObj = CreateUi("DialoguePanel", canvasObj.GetComponent<RectTransform>());
        panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 48f);
        panelRect.sizeDelta = new Vector2(1020f, 184f);

        Image panelBg = panelObj.AddComponent<Image>();
        panelBg.color = InkObsidian;
        if (panelBevelSprite != null)
        {
            panelBg.sprite = panelBevelSprite;
            panelBg.type = Image.Type.Sliced;
        }
        else
        {
            ZenithInkTheme.ApplyInkCard(panelBg, InkObsidian, sliced: true);
        }
        ZenithInkTheme.AddInkSplashAccent(panelRect, VermilionEmber, 3f);

        // Subtle ink rim outline
        GameObject borderObj = CreateUi("BevelBorder", panelRect);
        Stretch(borderObj.GetComponent<RectTransform>(), 0f, 0f);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.color = ZenithInkTheme.InkEdge;
        borderImg.raycastTarget = false;
        if (panelBevelSprite != null)
        {
            borderImg.sprite = panelBevelSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.fillCenter = false;
        }
        else
        {
            borderImg.enabled = false;
        }

        // Header: Clean Speaker Name only (no Seal icon, no Close button)
        GameObject headerObj = CreateUi("Header", panelRect);
        RectTransform headerRect = headerObj.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = new Vector2(0f, -18f);
        headerRect.sizeDelta = new Vector2(-72f, 42f);

        GameObject speakerObj = CreateUi("SpeakerName", headerRect);
        RectTransform speakerRect = speakerObj.GetComponent<RectTransform>();
        speakerRect.anchorMin = Vector2.zero;
        speakerRect.anchorMax = Vector2.one;
        speakerRect.offsetMin = Vector2.zero;
        speakerRect.offsetMax = Vector2.zero;
        TextMeshProUGUI spTmp = speakerObj.AddComponent<TextMeshProUGUI>();
        spTmp.text = speakerName;
        spTmp.font = headerFont;
        spTmp.fontSize = 30f;
        spTmp.fontStyle = FontStyles.Bold;
        spTmp.characterSpacing = 4f;
        spTmp.color = BoneIvory;
        spTmp.alignment = TextAlignmentOptions.MidlineLeft;
        spTmp.raycastTarget = false;
        speakerText = spTmp;

        // Divider line under header
        GameObject divObj = CreateUi("Divider", panelRect);
        RectTransform divRect = divObj.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0f, 1f);
        divRect.anchorMax = new Vector2(1f, 1f);
        divRect.pivot = new Vector2(0.5f, 1f);
        divRect.anchoredPosition = new Vector2(0f, -64f);
        divRect.sizeDelta = new Vector2(-72f, 6f);
        Image divImg = divObj.AddComponent<Image>();
        divImg.color = new Color(VermilionEmber.r, VermilionEmber.g, VermilionEmber.b, 0.72f);
        divImg.raycastTarget = false;
        if (brushDividerSprite != null)
        {
            divImg.sprite = brushDividerSprite;
        }

        // Body Dialogue Text
        GameObject bodyObj = CreateUi("BodyText", panelRect);
        RectTransform bodyRect = bodyObj.GetComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.offsetMin = new Vector2(38f, 24f);
        bodyRect.offsetMax = new Vector2(-38f, -78f);

        TextMeshProUGUI bdTmp = bodyObj.AddComponent<TextMeshProUGUI>();
        bdTmp.text = greetingLine;
        bdTmp.font = bodyFont;
        bdTmp.fontSize = 23f;
        bdTmp.lineSpacing = 8f;
        bdTmp.color = BoneIvory;
        bdTmp.alignment = TextAlignmentOptions.TopLeft;
        bdTmp.raycastTarget = false;
        bodyText = bdTmp;

        // Choices Row stacked above top-left of DialoguePanel (directly above "SƯ PHỤ")
        choicesRow = CreateUi("ChoicesRow", panelRect);
        RectTransform choicesRect = choicesRow.GetComponent<RectTransform>();
        choicesRect.anchorMin = new Vector2(0f, 1f);
        choicesRect.anchorMax = new Vector2(0f, 1f);
        choicesRect.pivot = new Vector2(0f, 0f);
        choicesRect.anchoredPosition = new Vector2(0f, 14f);
        choicesRect.sizeDelta = new Vector2(420f, 172f);

        VerticalLayoutGroup vlg = choicesRow.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.childAlignment = TextAnchor.LowerLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        skillButton = CreateOptionButton("BtnLearnSkill", choicesRect, "1", skillOptionLabel, new Vector2(420f, 50f), SelectLearnSkill, out skillButtonLabel);
        accessoryButton = CreateOptionButton("BtnUpgradeAccessory", choicesRect, "2", accessoryOptionLabel, new Vector2(420f, 50f), SelectUpgradeAccessory, out accessoryButtonLabel);
        string defaultStoryLabel = LocalizationService.TryGet("dlgOptStory", out string locStoryText) ? locStoryText : "Hỏi chuyện Thiên Đỉnh";
        storyButton = CreateOptionButton("BtnAskStory", choicesRect, "3", defaultStoryLabel, new Vector2(420f, 50f), SelectAskStory, out storyButtonLabel);

        EnsureStoryHintAndPanelClick(panelRect);

        // Sub-response Back Row at same top-left position above "SƯ PHỤ"
        subBackRow = CreateUi("SubBackRow", panelRect);
        RectTransform subRect = subBackRow.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 1f);
        subRect.anchorMax = new Vector2(0f, 1f);
        subRect.pivot = new Vector2(0f, 0f);
        subRect.anchoredPosition = new Vector2(0f, 14f);
        subRect.sizeDelta = new Vector2(280f, 50f);

        string defaultBackLabel = LocalizationService.Get("dlgBack");
        backButton = CreateOptionButton("BtnBack", subRect, null, defaultBackLabel, new Vector2(280f, 50f), () => ShowMainChoices(), out backButtonLabel);
        RectTransform backBtnRect = backButton.GetComponent<RectTransform>();
        backBtnRect.anchorMin = Vector2.zero;
        backBtnRect.anchorMax = Vector2.one;
        backBtnRect.offsetMin = Vector2.zero;
        backBtnRect.offsetMax = Vector2.zero;
        subBackRow.SetActive(false);
        RefreshLocalizedTexts();
    }

    private Button CreateOptionButton(string name, RectTransform parent, string keyHint, string label, Vector2 size, Action onClick, out TMP_Text labelTmp, bool compact = false)
    {
        GameObject btnObj = CreateUi(name, parent);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.sizeDelta = size;
        LayoutElement le = btnObj.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;

        // Flip background & frame horizontally so the vermilion accent stripe sits on the trailing (right) edge
        GameObject bgObj = CreateUi("Background", btnRect);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        Stretch(bgRect, 0f, 0f);
        bgRect.localScale = new Vector3(-1f, 1f, 1f);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = SlateSurface;
        if (skewMaskSprite != null)
        {
            bgImg.sprite = skewMaskSprite;
            bgImg.type = Image.Type.Sliced;
        }

        GameObject frameObj = CreateUi("Frame", btnRect);
        RectTransform frameRect = frameObj.GetComponent<RectTransform>();
        Stretch(frameRect, 0f, 0f);
        frameRect.localScale = new Vector3(-1f, 1f, 1f);
        Image frameImg = frameObj.AddComponent<Image>();
        frameImg.color = new Color(SoftRim.r, SoftRim.g, SoftRim.b, compact ? 0.35f : SoftRim.a);
        frameImg.raycastTarget = false;
        if (skewFrameSprite != null)
        {
            frameImg.sprite = skewFrameSprite;
            frameImg.type = Image.Type.Sliced;
        }
        else
        {
            frameImg.enabled = false;
        }

        if (!string.IsNullOrEmpty(keyHint))
        {
            GameObject keyObj = CreateUi("Keycap", btnRect);
            RectTransform keyRect = keyObj.GetComponent<RectTransform>();
            keyRect.anchorMin = new Vector2(0f, 0.5f);
            keyRect.anchorMax = new Vector2(0f, 0.5f);
            keyRect.pivot = new Vector2(0.5f, 0.5f);
            keyRect.anchoredPosition = new Vector2(54f, 0f);
            keyRect.sizeDelta = new Vector2(keyHint.Length > 1 ? 44f : 32f, 32f);

            Image keyImg = keyObj.AddComponent<Image>();
            keyImg.color = SlateSurface;
            keyImg.raycastTarget = false;
            if (keycapSprite != null)
            {
                keyImg.sprite = keycapSprite;
                keyImg.type = Image.Type.Sliced;
            }

            GameObject keyTxtObj = CreateUi("KeyText", keyRect);
            Stretch(keyTxtObj.GetComponent<RectTransform>(), 0f, 0f);
            TextMeshProUGUI keyTmp = keyTxtObj.AddComponent<TextMeshProUGUI>();
            keyTmp.text = keyHint;
            keyTmp.font = bodyFont;
            keyTmp.fontSize = keyHint.Length > 1 ? 13f : 18f;
            keyTmp.fontStyle = FontStyles.Bold;
            keyTmp.color = BoneIvory;
            keyTmp.alignment = TextAlignmentOptions.Center;
            keyTmp.raycastTarget = false;
        }

        GameObject labelObj = CreateUi("Label", btnRect);
        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        Stretch(labelRect, 0f, 0f);
        if (!string.IsNullOrEmpty(keyHint))
        {
            labelRect.offsetMin = new Vector2(keyHint.Length > 1 ? 86f : 78f, 0f);
            labelRect.offsetMax = new Vector2(-34f, 0f);
        }
        else
        {
            labelRect.offsetMin = new Vector2(32f, 0f);
            labelRect.offsetMax = new Vector2(-34f, 0f);
        }
        labelTmp = labelObj.AddComponent<TextMeshProUGUI>();
        labelTmp.text = label;
        labelTmp.font = bodyFont;
        labelTmp.fontSize = compact ? 17f : 22f;
        labelTmp.enableAutoSizing = true;
        labelTmp.fontSizeMin = compact ? 13f : 14f;
        labelTmp.fontSizeMax = compact ? 17f : 22f;
        labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
        labelTmp.overflowMode = TextOverflowModes.Ellipsis;
        labelTmp.fontStyle = FontStyles.Bold;
        labelTmp.color = BoneIvory;
        labelTmp.alignment = string.IsNullOrEmpty(keyHint) ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        labelTmp.raycastTarget = false;

        Button btn = btnObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => onClick?.Invoke());

        AddHoverFeedback(btnObj, bgImg, frameImg, labelTmp);
        return btn;
    }

    private static void AddHoverFeedback(GameObject target, Image bg, Image frame, TMP_Text label)
    {
        EventTrigger trigger = target.AddComponent<EventTrigger>();

        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ =>
        {
            UIAudioHooks.Play(UISound.Hover);
            bg.color = new Color(VermilionEmber.r * 0.45f, VermilionEmber.g * 0.25f, VermilionEmber.b * 0.22f, 0.96f);
            frame.color = BoneIvory;
            label.color = Color.white;
        });
        trigger.triggers.Add(enter);

        EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ =>
        {
            bg.color = SlateSurface;
            frame.color = SoftRim;
            label.color = BoneIvory;
        });
        trigger.triggers.Add(exit);
    }

    private void EnsureStoryHintAndPanelClick(RectTransform targetPanel)
    {
        if (targetPanel == null) return;

        Transform existingHint = targetPanel.Find("StoryContinueHint");
        if (existingHint != null)
        {
            storyContinueHintText = existingHint.GetComponent<TMP_Text>();
        }
        else
        {
            GameObject hintObj = CreateUi("StoryContinueHint", targetPanel);
            RectTransform hintRt = hintObj.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(1f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(1f, 0f);
            hintRt.anchoredPosition = new Vector2(-28f, 12f);
            hintRt.sizeDelta = new Vector2(420f, 24f);

            var tmp = hintObj.AddComponent<TextMeshProUGUI>();
            tmp.font = bodyFont;
            tmp.fontSize = 14f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ZenithInkTheme.SoftBone;
            tmp.alignment = TextAlignmentOptions.MidlineRight;
            tmp.raycastTarget = false;
            storyContinueHintText = tmp;
            hintObj.SetActive(false);
        }

        EventTrigger panelTrigger = targetPanel.GetComponent<EventTrigger>();
        if (panelTrigger == null)
        {
            panelTrigger = targetPanel.gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(_ =>
            {
                if (IsOpen && inStorySequence) AdvanceStoryOrComplete();
            });
            panelTrigger.triggers.Add(click);
        }
    }

    private static GameObject CreateUi(string name, RectTransform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void Stretch(RectTransform rect, float padX, float padY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
    }
}
