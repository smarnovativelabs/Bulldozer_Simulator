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
            rewardRoot = new GameObject("Rewarded Cash", typeof(RectTransform));
            rewardRoot.transform.SetParent(canvasObject.transform, false);
            var rewardRect = (RectTransform)rewardRoot.transform; // Portrait: above the store sheet, clear of the joystick and cart button.
            rewardRect.anchorMin = rewardRect.anchorMax = new Vector2(.5f,1); rewardRect.anchoredPosition = new Vector2(0,-300);
            rewardButton = MakeButton(rewardRoot.transform, "WATCH VIDEO", Vector2.zero, new Vector2(380,62), () => { QuarryOnlineServices.Instance?.WatchReward(); });
            rewardText = rewardButton.GetComponentInChildren<Text>();
            gate.SetActive(false); purchaseRoot.SetActive(false); countdownRoot.SetActive(false); rewardRoot.SetActive(false);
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
            rewardRoot.SetActive(!blocked&&ui&&ui.shopPage&&ui.shopPage.activeInHierarchy);
            if(rewardRoot.activeSelf){StyleReward(ui);rewardButton.interactable=online&&online.RewardReady;string label=online&&online.RewardReady?"WATCH VIDEO  +$"+online.settings.rewardedCashAmount:"REWARD VIDEO LOADING";if(rewardLabel){if(rewardLabel.text!=label)rewardLabel.text=label;}else rewardText.text=label;}
            var store=QuarryStore.Instance;
            bool purchasing=store&&store.CheckoutPending;
            if(!purchasing){purchaseDismissed=false;purchaseStarted=Time.unscaledTime;}
            purchaseRoot.SetActive(purchasing&&!purchaseDismissed&&!blocked);
            if(purchaseRoot.activeSelf){bool slow=Time.unscaledTime-purchaseStarted>=30;purchaseText.text=slow?"Purchase is pending. You can continue playing; delivery will recover automatically.":"Contacting store...";dismissButton.gameObject.SetActive(slow);}
        }
        // Reuses the game font and amber button art once the gameplay UI exists; the legacy label stays as fallback.
        void StyleReward(Bulldozer.UI.QuarryGameUI ui)
        {
            if(rewardLabel||!ui||!ui.cash)return;
            var image=rewardButton.GetComponent<Image>();var art=ui.buyButtons!=null&&ui.buyButtons.Length>0&&ui.buyButtons[0]?ui.buyButtons[0].GetComponent<Image>():null;
            if(art&&art.sprite){image.sprite=art.sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=art.pixelsPerUnitMultiplier;image.color=Color.white;}
            var go=new GameObject("Label TMP",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));go.transform.SetParent(rewardButton.transform,false);
            var rect=(RectTransform)go.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            rewardLabel=go.GetComponent<TMPro.TextMeshProUGUI>();rewardLabel.font=ui.cash.font;rewardLabel.fontSharedMaterial=ui.cash.font.material;rewardLabel.fontSize=26;rewardLabel.alignment=TMPro.TextAlignmentOptions.Center;rewardLabel.color=new Color(.17f,.1f,.02f);rewardLabel.raycastTarget=false;
            rewardText.gameObject.SetActive(false);
        }
        // Ad warning in the game's own style: amber strip under the objective stack, "AD BREAK IN" plus a big
        // number that pops and ticks each second. Falls back to the legacy label before gameplay UI exists.
        TMPro.TMP_Text countdownLabel,countdownNumber;int countdownShown=-1;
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
            if(!countdownNumber){countdownText.text="Displaying ad in "+seconds+" seconds";return;}
            countdownNumber.text=seconds.ToString();
            var number=countdownNumber.rectTransform;number.DOKill(true);number.localScale=Vector3.one;
            number.DOPunchScale(Vector3.one*.45f,.35f,6,.5f).SetUpdate(true).SetLink(countdownRoot);
            Bulldozer.UI.QuarryAudio.PlayUI(Bulldozer.UI.QuarryAudio.UiCue.Tick,1+(5-Mathf.Clamp(seconds,1,5))*.12f);
        }
        void StyleCountdown(Bulldozer.UI.QuarryGameUI ui)
        {
            if(countdownNumber||!ui||!ui.cash||!ui.notification)return;
            var rect=(RectTransform)countdownRoot.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);
            rect.anchoredPosition=new Vector2(0,-386);rect.sizeDelta=new Vector2(360,76);
            var image=countdownRoot.GetComponent<Image>();var art=ui.notification.GetComponent<Image>();
            if(art&&art.sprite){image.sprite=art.sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=art.pixelsPerUnitMultiplier;image.color=Color.white;}
            countdownText.gameObject.SetActive(false);
            countdownLabel=Tmp("Label",ui,new Vector2(.08f,0),new Vector2(.72f,1),26,TMPro.TextAlignmentOptions.MidlineRight);countdownLabel.text="AD BREAK IN";
            countdownNumber=Tmp("Number",ui,new Vector2(.72f,0),new Vector2(.92f,1),46,TMPro.TextAlignmentOptions.Center);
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
