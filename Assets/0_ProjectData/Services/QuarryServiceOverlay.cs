using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using DG.Tweening;

namespace Bulldozer.Services
{
    // Small placeholder UI, one canvas and the shared built-in font. Replace with supplied sprites later.
    public sealed class QuarryServiceOverlay : MonoBehaviour
    {
        public static bool ConnectionBlocked => QuarryServicesRoot.Instance &&
            (!QuarryServicesRoot.Instance.connectivity || !QuarryServicesRoot.Instance.connectivity.IsReady ||
             QuarryServicesRoot.Instance.connectivity.Status != ConnectivityStatus.Online);
        public static bool BlocksInput => ConnectionBlocked || (QuarryOnlineServices.Instance && QuarryOnlineServices.Instance.AdShowing);
        public static bool ConnectionPanelRequired => ConnectionBlocked && QuarryServicesRoot.Instance &&
            QuarryServicesRoot.Instance.connectivity && QuarryServicesRoot.Instance.connectivity.ConnectionProblem;
        public bool ConnectionPanelVisible => gate && gate.activeSelf;
        GameObject gate, countdownRoot, rewardRoot, purchaseRoot;
        Text gateText, countdownText, rewardText, purchaseText;
        Button rewardButton, dismissButton;
        TMPro.TMP_Text rewardLabel;
        bool purchaseDismissed, previousConnection;
        bool heldClock;
        float savedTimeScale = 1;
        float purchaseStarted, nextRefresh;
        Font font;
        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Online Services UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(720, 1280); scaler.matchWidthOrHeight = .5f;
            gate = Panel(canvasObject.transform, "Internet Required", new Vector2(0,0), Vector2.zero, true);
            gateText = Label(gate.transform, "Connection", new Vector2(0, 50), new Vector2(720, 150), 30);
            MakeButton(gate.transform, "RETRY", new Vector2(0, -90), new Vector2(240, 64), () => { QuarryServicesRoot.Instance?.connectivity.CheckNow(); }).name = "Retry Internet";
            purchaseRoot = Panel(canvasObject.transform, "Purchase Status", Vector2.zero, new Vector2(700, 260), false);
            purchaseText = Label(purchaseRoot.transform, "Status", new Vector2(0, 40), new Vector2(650, 130), 24);
            dismissButton = MakeButton(purchaseRoot.transform, "CONTINUE PLAYING", new Vector2(0,-75), new Vector2(320,60), () => { purchaseDismissed = true; });
            countdownRoot = Panel(canvasObject.transform, "Ad Countdown", new Vector2(0,250), new Vector2(500,64), false);
            countdownText = Label(countdownRoot.transform, "Countdown", Vector2.zero, new Vector2(480,60), 26);
            overlayCanvas = canvasObject.transform;
            BuildReward();
            gate.SetActive(false); purchaseRoot.SetActive(false); countdownRoot.SetActive(false);
            art = Resources.Load<QuarryOverlayArt>("QuarryOverlayArt");
            if (art && art.boldFont) { StyleGate(); StylePurchase(); }
        }
        Transform overlayCanvas;
        // StyleReward moves the reward button into the gameplay store sheet. That sheet belongs to the gameplay
        // scene, so every scene load (next excavation, retry, menu) destroys the button with it while this
        // overlay survives (DontDestroyOnLoad). Build a fresh one whenever that happens.
        void BuildReward()
        {
            rewardRoot = new GameObject("Rewarded Cash", typeof(RectTransform));
            rewardRoot.transform.SetParent(overlayCanvas, false);
            var rewardRect = (RectTransform)rewardRoot.transform; // Portrait: above the store sheet, clear of the joystick and cart button.
            rewardRect.anchorMin = rewardRect.anchorMax = new Vector2(.5f,1); rewardRect.anchoredPosition = new Vector2(0,-300);
            rewardButton = MakeButton(rewardRoot.transform, "WATCH VIDEO", Vector2.zero, new Vector2(380,62), () => { Bulldozer.UI.QuarryGameUI.Instance?.feedback.Play(); QuarryOnlineServices.Instance?.WatchReward(); });
            rewardText = rewardButton.GetComponentInChildren<Text>();
            rewardLabel = null; rewardIcon = null;
            rewardRoot.SetActive(false);
        }
        // ---------- Game-styled service panels (fall back to the legacy placeholders without art) ----------
        QuarryOverlayArt art;
        RectTransform gateCard, gateSpinner;
        TMPro.TMP_Text purchaseLabel;
        bool gateWasShown;
        public bool GateStyled => gateCard;
        void StyleGate()
        {
            gate.GetComponent<Image>().color = new Color(.02f, .03f, .035f, .94f);
            gateText.gameObject.SetActive(false);
            gateCard = Box("Card", gate.transform, Vector2.zero, new Vector2(560, 450), art.panel, art.panelMultiplier, Color.white);
            Box("Icon", gateCard, new Vector2(0, 142), new Vector2(92, 86), art.warning, 0, new Color(1, .74f, .24f));
            Tmp(gateCard, "Title", new Vector2(0, 62), new Vector2(480, 56), art.boldFont, 36, Color.white).text = "NO INTERNET CONNECTION";
            Tmp(gateCard, "Body", new Vector2(0, -12), new Vector2(470, 90), art.bodyFont ? art.bodyFont : art.boldFont, 22, new Color(.8f, .85f, .88f)).text =
                "Connect to Wi-Fi or mobile data to keep playing.\nThe game reconnects by itself, or tap Retry.";
            var retry = gate.transform.Find("Retry Internet") as RectTransform;
            if (retry) { retry.SetParent(gateCard, false); retry.anchoredPosition = new Vector2(0, -118); retry.sizeDelta = new Vector2(300, 78); StyleButton(retry.GetComponent<Button>(), "RETRY"); }
            gateSpinner = Box("Spinner", gateCard, new Vector2(-132, -186), new Vector2(28, 28), art.spinner, 0, new Color(.75f, .8f, .83f));
            var status = Tmp(gateCard, "Status", new Vector2(28, -186), new Vector2(250, 32), art.bodyFont ? art.bodyFont : art.boldFont, 18, new Color(.62f, .68f, .72f));
            status.alignment = TMPro.TextAlignmentOptions.MidlineLeft; status.text = "Checking automatically...";
        }
        void StylePurchase()
        {
            var rect = (RectTransform)purchaseRoot.transform; rect.sizeDelta = new Vector2(600, 300);
            var image = purchaseRoot.GetComponent<Image>(); Sliced(image, art.panel, art.panelMultiplier);
            purchaseText.gameObject.SetActive(false);
            purchaseLabel = Tmp(rect, "Status TMP", new Vector2(0, 46), new Vector2(520, 130), art.bodyFont ? art.bodyFont : art.boldFont, 24, Color.white);
            var dismiss = (RectTransform)dismissButton.transform; dismiss.anchoredPosition = new Vector2(0, -86); dismiss.sizeDelta = new Vector2(340, 74);
            StyleButton(dismissButton, "CONTINUE PLAYING");
        }
        void StyleButton(Button button, string label)
        {
            if (!button) return;
            Sliced(button.GetComponent<Image>(), art.button, art.buttonMultiplier);
            var legacy = button.GetComponentInChildren<Text>(true); if (legacy) legacy.gameObject.SetActive(false);
            var text = Tmp((RectTransform)button.transform, "Label TMP", Vector2.zero, Vector2.zero, art.boldFont, 26, new Color(.17f, .1f, .02f));
            var r = text.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; // The amber face sits slightly above the sprite centre (thicker bottom rim): lift the label onto it.
            r.offsetMin = new Vector2(24, 14); r.offsetMax = new Vector2(-24, -4); text.text = label;
        }
        static void Sliced(Image image, Sprite sprite, float multiplier)
        {
            if (!image || !sprite) return;
            image.sprite = sprite; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = multiplier; image.color = Color.white;
        }
        static RectTransform Box(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite, float multiplier, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchoredPosition = position; r.sizeDelta = size;
            var image = go.GetComponent<Image>(); image.sprite = sprite; image.color = color; image.raycastTarget = false;
            if (multiplier > 0 && sprite) { image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = multiplier; } else image.preserveAspect = true;
            return r;
        }
        static TMPro.TMP_Text Tmp(RectTransform parent, string name, Vector2 position, Vector2 size, TMPro.TMP_FontAsset font, float fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchoredPosition = position; r.sizeDelta = size;
            var t = go.GetComponent<TMPro.TextMeshProUGUI>(); t.font = font; t.fontSharedMaterial = font.material; t.fontSize = fontSize; t.color = color;
            t.alignment = TMPro.TextAlignmentOptions.Center; t.raycastTarget = false; t.enableAutoSizing = true; t.fontSizeMin = 13; t.fontSizeMax = fontSize; return t;
        }
        // Per-frame bits that must run even while the gate pauses gameplay (time scale 0).
        void AnimateGate()
        {
            if (!gateCard) return;
            bool shown = gate.activeSelf;
            if (shown && !gateWasShown) { gateCard.DOKill(); gateCard.localScale = Vector3.one * .9f; gateCard.DOScale(1, .3f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gate); }
            gateWasShown = shown;
            if (shown && gateSpinner) gateSpinner.Rotate(0, 0, -240 * Time.unscaledDeltaTime);
        }
        GameObject Panel(Transform parent, string name, Vector2 position, Vector2 size, bool fill)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform;
            if (fill) { rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero; }
            else { rect.sizeDelta=size;rect.anchoredPosition=position; }
            go.GetComponent<Image>().color=new Color(.035f,.065f,.08f,.97f); return go;
        }
        Text Label(Transform parent,string name,Vector2 position,Vector2 size,int fontSize)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.sizeDelta=size;rect.anchoredPosition=position;
            var text=go.GetComponent<Text>();text.font=font;text.fontSize=fontSize;text.alignment=TextAnchor.MiddleCenter;text.color=Color.white;text.raycastTarget=false;return text;
        }
        Button MakeButton(Transform parent,string label,Vector2 position,Vector2 size,UnityEngine.Events.UnityAction action)
        {
            var go=Panel(parent,label,position,size,false);go.GetComponent<Image>().color=new Color(.9f,.57f,.12f);
            var button=go.AddComponent<Button>();button.onClick.AddListener(action);
            Label(go.transform,"Label",Vector2.zero,size-Vector2.one*12,22).text=label;return button;
        }
        void Update()
        {
            AnimateGate();
            if (!gate || Time.unscaledTime < nextRefresh) return; nextRefresh=Time.unscaledTime+.1f;
            bool blocked=ConnectionBlocked;
            if (blocked) { if (!heldClock) { savedTimeScale=Time.timeScale; heldClock=true; } Time.timeScale=0; }
            else if (heldClock) { heldClock=false; Time.timeScale=savedTimeScale; }
            bool showConnection=ConnectionPanelRequired;
            gate.SetActive(showConnection);if(showConnection){gate.transform.SetAsLastSibling();gateText.text="CONNECTION COULD NOT BE VERIFIED\nCheck your connection and retry. Checking automatically...";Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
            if(previousConnection!=showConnection){QuarryOnlineServices.Instance?.Event(showConnection?"internet_gate_shown":"internet_gate_hidden");previousConnection=showConnection;}
            var online=QuarryOnlineServices.Instance;
            bool countdown=online && online.AdCountdownSeconds>0;
            var ui=Bulldozer.UI.QuarryGameUI.Instance;
            UpdateCountdown(countdown&&!blocked,countdown?Mathf.CeilToInt(online.AdCountdownSeconds):0,ui);
            if(!rewardRoot)BuildReward(); // destroyed with the previous gameplay scene's store sheet
            rewardRoot.SetActive(!blocked&&ui&&ui.shopPage&&ui.shopPage.activeInHierarchy);
            if(rewardRoot.activeSelf){StyleReward(ui);rewardButton.interactable=online&&online.RewardReady;string label=online&&online.RewardReady?"WATCH AD   <color=#2A6B1E>+$"+online.settings.rewardedCashAmount+"</color>":"AD LOADING...";if(rewardLabel){if(rewardLabel.text!=label)rewardLabel.text=label;}else rewardText.text=label;}
            var store=QuarryStore.Instance;
            bool purchasing=store&&store.CheckoutPending;
            if(!purchasing){purchaseDismissed=false;purchaseStarted=Time.unscaledTime;}
            purchaseRoot.SetActive(purchasing&&!purchaseDismissed&&!blocked);
            if(purchaseRoot.activeSelf){bool slow=Time.unscaledTime-purchaseStarted>=30;purchaseText.text=slow?"Purchase is pending. You can continue playing; delivery will recover automatically.":"Contacting store...";if(purchaseLabel&&purchaseLabel.text!=purchaseText.text)purchaseLabel.text=purchaseText.text;dismissButton.gameObject.SetActive(slow);}
        }
        // Reuses the game font and amber button art once the gameplay UI exists; the legacy label stays as fallback.
        RectTransform rewardIcon;
        void StyleReward(Bulldozer.UI.QuarryGameUI ui)
        {
            if(rewardLabel||!ui||!ui.cash)return;
            var image=rewardButton.GetComponent<Image>();var art=ui.buyButtons!=null&&ui.buyButtons.Length>0&&ui.buyButtons[0]?ui.buyButtons[0].GetComponent<Image>():null;
            if(art&&art.sprite){image.sprite=art.sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=art.pixelsPerUnitMultiplier;image.color=Color.white;}
            var go=new GameObject("Label TMP",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));go.transform.SetParent(rewardButton.transform,false);
            var rect=(RectTransform)go.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            rewardLabel=go.GetComponent<TMPro.TextMeshProUGUI>();rewardLabel.font=ui.cash.font;rewardLabel.fontSharedMaterial=ui.cash.font.material;rewardLabel.fontSize=28;rewardLabel.alignment=TMPro.TextAlignmentOptions.Center;rewardLabel.color=new Color(.17f,.1f,.02f);rewardLabel.raycastTarget=false;
            rewardText.gameObject.SetActive(false);
            // Lives inside the store sheet, in the row under the two offers, so it scales and animates with the sheet.
            var buttonRect=(RectTransform)rewardButton.transform;
            if(ui.shopPage)
            {
                var root=(RectTransform)rewardRoot.transform;root.SetParent(ui.shopPage.transform,false);
                root.anchorMin=root.anchorMax=new Vector2(0,1);root.pivot=new Vector2(0,1);root.anchoredPosition=new Vector2(0,-290);root.sizeDelta=new Vector2(620,64);root.localScale=Vector3.one;
                buttonRect.anchorMin=buttonRect.anchorMax=new Vector2(.5f,.5f);buttonRect.anchoredPosition=Vector2.zero;buttonRect.sizeDelta=new Vector2(620,64); // "Store status" sits under the button row in the scene (y -436), clear of this button.
            }
            // The play/video icon (same one as the ad countdown strip) marks this as a rewarded ad.
            rect.offsetMin=new Vector2(84,0);rect.offsetMax=new Vector2(-20,0);
            if(ui.adIcon)
            {
                var icon=new GameObject("Ad Icon",typeof(RectTransform),typeof(Image));icon.transform.SetParent(rewardButton.transform,false);
                var r=(RectTransform)icon.transform;r.anchorMin=r.anchorMax=new Vector2(0,.5f);r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(52,2);r.sizeDelta=new Vector2(46,50);
                var img=icon.GetComponent<Image>();img.sprite=ui.adIcon;img.preserveAspect=true;img.color=new Color(.17f,.1f,.02f);img.raycastTarget=false;
                rewardIcon=r;
            }
        }
        // Ad warning in the game's own style: amber strip under the objective stack, "AD BREAK IN" plus a big
        // number that pops and ticks each second. Falls back to the legacy label before gameplay UI exists.
        TMPro.TMP_Text countdownLabel;int countdownShown=-1;
        public int CountdownShown=>countdownRoot&&countdownRoot.activeSelf?countdownShown:-1;
        void UpdateCountdown(bool show,int seconds,Bulldozer.UI.QuarryGameUI ui)
        {
            var rect=(RectTransform)countdownRoot.transform;
            if(!show){if(countdownRoot.activeSelf){rect.DOKill();countdownRoot.SetActive(false);}countdownShown=-1;return;}
            StyleCountdown(ui);
            if(!countdownRoot.activeSelf)
            {
                countdownRoot.SetActive(true);rect.DOKill();rect.localScale=Vector3.one*.7f;
                rect.DOScale(1,.35f).SetEase(DG.Tweening.Ease.OutBack,2.5f).SetUpdate(true).SetLink(countdownRoot);
            }
            if(seconds==countdownShown)return;countdownShown=seconds;
            if(!countdownLabel){countdownText.text="Displaying ad in "+seconds+" seconds";return;}
            // One centred line, so the words and the number always sit together in the middle of their area.
            // The big number drops by half its extra height, so its middle lines up with the middle of the words.
            countdownLabel.text="AD BREAK IN  <size=150%><voffset=-0.11em>"+seconds+"</voffset></size>";
            var label=countdownLabel.rectTransform;label.DOKill(true);label.localScale=Vector3.one;
            CentreCountdown();
            label.DOPunchScale(Vector3.one*.12f,.3f,6,.5f).SetUpdate(true).SetLink(countdownRoot);
            if(countdownIcon){var icon=countdownIcon.rectTransform;icon.DOKill(true);icon.localScale=Vector3.one;icon.DOPunchScale(Vector3.one*.3f,.3f,6,.5f).SetUpdate(true).SetLink(countdownRoot);}
            Bulldozer.UI.QuarryAudio.PlayUI(Bulldozer.UI.QuarryAudio.UiCue.Tick,1+(5-Mathf.Clamp(seconds,1,5))*.12f);
        }
        Image countdownIcon;
        void StyleCountdown(Bulldozer.UI.QuarryGameUI ui)
        {
            if(countdownLabel||!ui||!ui.cash||!ui.notification)return;
            var rect=(RectTransform)countdownRoot.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);
            // Centred, like the objective, bonus and notice rows above it.
            rect.anchoredPosition=new Vector2(0,-436);rect.sizeDelta=new Vector2(360,76);
            var image=countdownRoot.GetComponent<Image>();var art=ui.notification.GetComponent<Image>();
            if(art&&art.sprite){image.sprite=art.sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=art.pixelsPerUnitMultiplier;image.color=Color.white;}
            countdownText.gameObject.SetActive(false);
            if(ui.adIcon)
            {
                // Play/video icon sits right before the words; CentreCountdown keeps icon + words centred as one group.
                var go=new GameObject("Ad Icon",typeof(RectTransform),typeof(Image));go.transform.SetParent(countdownRoot.transform,false);
                var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(32,36);
                countdownIcon=go.GetComponent<Image>();countdownIcon.sprite=ui.adIcon;countdownIcon.preserveAspect=true;countdownIcon.color=new Color(.17f,.1f,.02f);countdownIcon.raycastTarget=false;
            }
            countdownLabel=Tmp("Label",ui,new Vector2(.5f,.5f),new Vector2(.5f,.5f),30,TMPro.TextAlignmentOptions.CenterGeoAligned);
            countdownLabel.enableAutoSizing=false;countdownLabel.rectTransform.sizeDelta=new Vector2(260,68);
        }
        // The strip sprite's visible plate is 7 px above the rect centre (its bottom rows are drop shadow).
        // The words are centred on that plate by their glyph shapes; the play icon sits at the plate's left end, by the rivet.
        const float PlateCentreY=7;
        void CentreCountdown()
        {
            var label=countdownLabel.rectTransform;label.sizeDelta=new Vector2(260,60);label.anchoredPosition=new Vector2(0,PlateCentreY);
            if(countdownIcon){var icon=countdownIcon.rectTransform;icon.anchorMin=icon.anchorMax=new Vector2(0,.5f);icon.sizeDelta=new Vector2(28,32);icon.anchoredPosition=new Vector2(54,PlateCentreY-5);} // the play sprite's art sits 5 px high in its frame
        }
        TMPro.TMP_Text Tmp(string name,Bulldozer.UI.QuarryGameUI ui,Vector2 min,Vector2 max,float size,TMPro.TextAlignmentOptions alignment)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));go.transform.SetParent(countdownRoot.transform,false);
            var r=(RectTransform)go.transform;r.anchorMin=min;r.anchorMax=max;r.offsetMin=new Vector2(0,4);r.offsetMax=new Vector2(0,-4);
            var t=go.GetComponent<TMPro.TextMeshProUGUI>();t.font=ui.cash.font;t.fontSharedMaterial=ui.cash.font.material;t.fontSize=size;t.alignment=alignment;
            t.color=new Color(.17f,.1f,.02f);t.raycastTarget=false;t.enableAutoSizing=true;t.fontSizeMin=14;t.fontSizeMax=size;return t;
        }
        void OnDestroy() { if (heldClock) Time.timeScale=savedTimeScale; }
    }
}
