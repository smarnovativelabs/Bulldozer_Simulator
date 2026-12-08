using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using DG.Tweening;
using Bulldozer.Player;
namespace Bulldozer.UI {
 public sealed class QuarryGameUI : MonoBehaviour {
  public MinerController player;public MinerEquipment equipment;public MinerUpgradeArea workbench;public QuarryUIFeedback feedback;public QuarryModal modal;
  public GameObject settingsPage,pausePage,upgradePage,inventoryPage,confirmationPage,performanceOptions,shopPage,privacyPage,tasksPage;
  [Tooltip("Shown on the upgrades button while an upgrade is affordable.")] public GameObject upgradeBadge;
  [Tooltip("Cash header punched while the balance counts up.")] public RectTransform cashPunch;
  [Tooltip("Icon on the ad countdown strip (read by the services overlay).")] public Sprite adIcon;
  [Tooltip("Icon of the CART upgrade row, shown once the cart is bought.")] public Sprite cartIcon;
  Tween cashTween;int shownCash=int.MinValue;
  public TMP_Text modalTitle,cash,inventorySummary,inventoryFooter,upgradeFooter,performanceLabel,notificationText;
  public TMP_Text[] inventoryCounts,upgradeValues,upgradePrices;public RectTransform[] upgradeIcons;public UnityEngine.UI.Image[] upgradeCards;public UnityEngine.UI.Button[] buyButtons;
  public UnityEngine.UI.Slider volume;public QuarryToggle soundToggle,vibrationToggle;public CanvasGroup notification;public RectTransform notificationRect;
  public static QuarryGameUI Instance{get;private set;}public static bool BlocksInput=>Instance&&(Instance.modal&&Instance.modal.gameObject.activeSelf||Instance.LowCashVisible);
  float previousTimeScale=1,poll;int previousCash;bool insideWorkbench;string page="";int storage;float[] nextFeedback=new float[4];Tween[] cardTweens=new Tween[4],iconTweens=new Tween[4],priceTweens=new Tween[4],valueTweens=new Tween[4];Vector2[] priceHomes;readonly Queue<string> notices=new Queue<string>();Sequence noticeTween;Vector2 noticeHome;
  readonly TMP_Text[] cashFloats=new TMP_Text[4];int cashFloatNext,pendingCashDelta;float cashFloatAt;UnityEngine.UI.Button storeButton;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset()=>Instance=null;
  // Pooled "+$50" / "-$180" label under the cash header: income drifts up toward the counter, spending drops away from it.
  void FloatCash(int delta){
   if(delta==0||!cash)return;
   var label=cashFloats[cashFloatNext];cashFloatNext=(cashFloatNext+1)%cashFloats.Length;
   if(!label){
    var go=new GameObject("Cash Float",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(cash.canvas?cash.canvas.rootCanvas.transform:cash.transform.root,false);
    label=go.GetComponent<TextMeshProUGUI>();label.font=cash.font;label.fontSharedMaterial=cash.font.material;label.fontSize=46;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;label.fontStyle=FontStyles.Bold;
    var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(280,64);cashFloats[(cashFloatNext+cashFloats.Length-1)%cashFloats.Length]=label;
   }
   DOTween.Kill(label);var rt=label.rectTransform;rt.DOKill();label.gameObject.SetActive(true);label.transform.SetAsLastSibling();
   label.text=(delta>0?"+$":"-$")+Mathf.Abs(delta);label.color=delta>0?new Color(.49f,.94f,.54f):new Color(1f,.42f,.36f);
   var anchor=cash.rectTransform;rt.position=anchor.TransformPoint(anchor.rect.center);rt.anchoredPosition+=Vector2.down*78;
   float startY=rt.anchoredPosition.y;label.alpha=0;rt.localScale=Vector3.one*.6f;
   DOTween.Sequence().SetUpdate(true).SetTarget(label).SetLink(label.gameObject)
    .Append(label.DOFade(1,.12f)).Join(rt.DOScale(1,.28f).SetEase(Ease.OutBack))
    .Join(rt.DOAnchorPosY(startY+(delta>0?16:-46),.9f).SetEase(Ease.OutCubic))
    .Insert(.65f,label.DOFade(0,.3f)).OnComplete(()=>label.gameObject.SetActive(false));
  }
  // "GET CASH" button on the upgrades sheet: a copy of the amber buy button that opens the store.
  void BuildStoreButton(){
   if(!shopPage||!upgradePage||storeButton||buyButtons==null||buyButtons.Length==0)return;
   var go=Instantiate(buyButtons[0].gameObject,upgradePage.transform);go.name="Store Button";
   var rt=(RectTransform)go.transform;rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);rt.sizeDelta=new Vector2(320,64);rt.anchoredPosition=new Vector2(150,-432);
   storeButton=go.GetComponent<UnityEngine.UI.Button>();storeButton.onClick.RemoveAllListeners();storeButton.interactable=true;storeButton.onClick.AddListener(()=>Open("shop"));
   foreach(var t in go.GetComponentsInChildren<TMP_Text>(true)){bool price=t.name=="Price";t.gameObject.SetActive(price);if(price){t.text="GET CASH  /  STORE";t.color=new Color(.1f,.12f,.13f);}}
  }
  // One shared "NOT ENOUGH CASH" pop-up for every purchase; its GET CASH button opens the store.
  // Built once from the sheet's own art (panel, amber button, close button, cash icon), so final sprites swap in with them.
  GameObject lowCash;TMP_Text lowCashBody;RectTransform lowCashCard;
  public bool LowCashVisible=>lowCash&&lowCash.activeSelf;
  public void ShowLowCash(int need){
   if(!BuildLowCash())return;
   lowCashBody.text="You need <color=#F5C04A>$"+need+"</color> more.\nGet cash from the store.";
   lowCash.SetActive(true);lowCash.transform.SetAsLastSibling();
   var group=lowCash.GetComponent<CanvasGroup>();group.DOKill();lowCashCard.DOKill();group.alpha=0;group.blocksRaycasts=true;lowCashCard.localScale=Vector3.one*.85f;
   group.DOFade(1,.15f).SetUpdate(true).SetLink(lowCash);lowCashCard.DOScale(1,.3f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(lowCash);
  }
  public void HideLowCash(){
   if(!LowCashVisible)return;var group=lowCash.GetComponent<CanvasGroup>();group.DOKill();group.blocksRaycasts=false;
   group.DOFade(0,.12f).SetUpdate(true).SetLink(lowCash).OnComplete(()=>lowCash.SetActive(false));
  }
  static RectTransform UiRect(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size){
   var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;
   r.anchorMin=r.anchorMax=anchor;r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=position;r.sizeDelta=size;return r;
  }
  TMP_Text UiText(string name,Transform parent,TMP_Text style,Vector2 position,Vector2 size,float fontSize,Color color){
   var t=UiRect(name,parent,new Vector2(.5f,1),position,size).gameObject.AddComponent<TextMeshProUGUI>();
   t.font=style.font;t.fontSharedMaterial=style.fontSharedMaterial;t.fontSize=fontSize;t.color=color;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.richText=true;return t;
  }
  bool BuildLowCash(){
   if(lowCash)return true;
   if(!modal||!modal.panel||!modalTitle||!pausePage)return false;
   var root=UiRect("Low Cash Popup",modal.transform.parent,Vector2.zero,Vector2.zero,Vector2.zero);root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
   lowCash=root.gameObject;lowCash.AddComponent<CanvasGroup>();
   // Tapping the dimmed background dismisses it.
   var dimImage=lowCash.AddComponent<UnityEngine.UI.Image>();dimImage.color=new Color(0,0,0,.55f);
   lowCash.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(HideLowCash);
   var art=modal.panel.GetComponent<UnityEngine.UI.Image>();
   lowCashCard=UiRect("Card",root,new Vector2(.5f,.5f),new Vector2(0,40),new Vector2(580,380));
   var card=lowCashCard.gameObject.AddComponent<UnityEngine.UI.Image>();if(art){card.sprite=art.sprite;card.type=art.type;card.pixelsPerUnitMultiplier=art.pixelsPerUnitMultiplier;card.color=art.color;}
   var cashIcon=shopPage?shopPage.transform.Find("Cash Pack/Icon")?.GetComponent<UnityEngine.UI.Image>():null;
   if(cashIcon&&cashIcon.sprite){var icon=UiRect("Icon",lowCashCard,new Vector2(.5f,1),new Vector2(0,-66),new Vector2(84,84)).gameObject.AddComponent<UnityEngine.UI.Image>();icon.sprite=cashIcon.sprite;icon.preserveAspect=true;icon.raycastTarget=false;}
   UiText("Title",lowCashCard,modalTitle,new Vector2(0,-142),new Vector2(520,52),38,modalTitle.color).text="NOT ENOUGH CASH";
   lowCashBody=UiText("Body",lowCashCard,upgradeFooter?upgradeFooter:modalTitle,new Vector2(0,-212),new Vector2(520,84),26,new Color(.9f,.9f,.88f));
   var resume=pausePage.transform.Find("Resume");
   if(resume){
    var go=Instantiate(resume.gameObject,lowCashCard);go.name="Get Cash";foreach(var g in go.GetComponentsInChildren<CanvasGroup>(true))g.alpha=1;var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=new Vector2(.5f,0);r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(0,62);r.sizeDelta=new Vector2(400,72);
    var button=go.GetComponent<UnityEngine.UI.Button>();button.onClick=new UnityEngine.UI.Button.ButtonClickedEvent();button.interactable=true;
    button.onClick.AddListener(()=>{lowCash.SetActive(false);Open("shop");});
    var label=go.GetComponentInChildren<TMP_Text>(true);if(label){label.text="GET CASH";label.fontSize=28;}
   }
   var close=modal.panel.Find("Close");
   if(close){var go=Instantiate(close.gameObject,lowCashCard);go.name="Close";var button=go.GetComponent<UnityEngine.UI.Button>();button.onClick=new UnityEngine.UI.Button.ButtonClickedEvent();button.onClick.AddListener(()=>{feedback.Play();HideLowCash();});}
   lowCash.SetActive(false);return true;
  }
  void PulseStoreButton(){if(!storeButton)return;storeButton.transform.DOKill(true);storeButton.transform.DOPunchScale(Vector3.one*.12f,.35f,5,.5f).SetUpdate(true).SetLink(storeButton.gameObject);}
  void Awake(){Instance=this;modal.Closed=ReleasePause;modal.gameObject.SetActive(false);notification.gameObject.SetActive(false);noticeHome=notificationRect.anchoredPosition;priceHomes=upgradePrices.Select(t=>t.rectTransform.anchoredPosition).ToArray();}
  void Start(){previousCash=equipment.Cash;volume.SetValueWithoutNotify(PlayerPrefs.GetFloat(QuarryUIFeedback.PreferencePrefix+"Volume",.8f));volume.onValueChanged.AddListener(SetVolume);for(int i=0;i<3;i++){int n=i;buyButtons[i].onClick.AddListener(()=>Purchase(n));}BuildStoreButton();BuildCartRow();Refresh();}
  // CART row (index 3): a copy of the PLAYER SPEED row, shown once the cart is bought. The sheet then grows by one
  // row height, so the other rows keep their size and nothing overlaps.
  const int CartRow=3;const float RowStep=115;
  float baseSheetHeight,basePanelHeight;Vector2 basePageSize,helpHome,storeHome;RectTransform cartRow,helpRow;
  void BuildCartRow(){
   if(buyButtons.Length>CartRow||!upgradeCards[2]||!upgradePage)return;
   var source=(RectTransform)upgradeCards[2].transform;
   cartRow=(RectTransform)Instantiate(source.gameObject,upgradePage.transform).transform;cartRow.name="CART";cartRow.SetSiblingIndex(source.GetSiblingIndex()+1);
   cartRow.anchoredPosition=source.anchoredPosition+Vector2.down*RowStep;
   foreach(var g in cartRow.GetComponentsInChildren<CanvasGroup>(true))g.alpha=1;
   TMP_Text Child(string n)=>cartRow.Find(n)?.GetComponent<TMP_Text>();
   var title=Child("Name");if(title)title.text="CART";
   var icon=cartRow.Find("Icon");var iconImage=icon?icon.GetComponent<UnityEngine.UI.Image>():null;if(iconImage&&cartIcon){iconImage.sprite=cartIcon;iconImage.preserveAspect=true;iconImage.useSpriteMesh=true;/* the Cart sprite outline cuts out the cash bundle beside it in the atlas */}
   var buy=cartRow.Find("Buy").GetComponent<UnityEngine.UI.Button>();buy.onClick=new UnityEngine.UI.Button.ButtonClickedEvent();buy.onClick.AddListener(()=>Purchase(CartRow));
   Array.Resize(ref upgradeCards,4);upgradeCards[CartRow]=cartRow.GetComponent<UnityEngine.UI.Image>();
   Array.Resize(ref upgradeIcons,4);upgradeIcons[CartRow]=(RectTransform)icon;
   Array.Resize(ref upgradeValues,4);upgradeValues[CartRow]=Child("Value");
   Array.Resize(ref upgradePrices,4);upgradePrices[CartRow]=buy.GetComponentInChildren<TMP_Text>(true);
   Array.Resize(ref buyButtons,4);buyButtons[CartRow]=buy;
   priceHomes=upgradePrices.Select(t=>t.rectTransform.anchoredPosition).ToArray();
   baseSheetHeight=modal.sheet?modal.sheet.sizeDelta.y:0;basePanelHeight=modal.panel.sizeDelta.y;basePageSize=((RectTransform)upgradePage.transform).sizeDelta;
   helpRow=upgradeFooter?upgradeFooter.rectTransform:null;if(helpRow)helpHome=helpRow.anchoredPosition;if(storeButton)storeHome=((RectTransform)storeButton.transform).anchoredPosition;
   cartRow.gameObject.SetActive(false);
  }
  // Grows the sheet for the CART row on the upgrades page only; every other page keeps the original height.
  void LayoutSheet(string target){
   if(!cartRow)return;bool tall=target=="upgrades"&&equipment.CartUnlocked;float extra=tall?RowStep:0;
   cartRow.gameObject.SetActive(tall);
   if(modal.sheet){var s=modal.sheet.sizeDelta;s.y=baseSheetHeight+extra;modal.sheet.sizeDelta=s;var fit=modal.sheet.GetComponent<QuarryPanelFit>();if(fit){fit.design.y=s.y;fit.Fit();}}
   var p=modal.panel.sizeDelta;p.y=basePanelHeight+extra;modal.panel.sizeDelta=p;
   ((RectTransform)upgradePage.transform).sizeDelta=basePageSize+Vector2.up*extra;
   if(helpRow)modal.SetRowHome(helpRow,helpHome+Vector2.down*extra);
   if(storeButton)modal.SetRowHome((RectTransform)storeButton.transform,storeHome+Vector2.down*extra);
  }
  void Update(){if(Bulldozer.Services.QuarryServiceOverlay.BlocksInput)return;if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame){if(LowCashVisible)HideLowCash();else if(BlocksInput)Close();else Open("pause");}if(Time.unscaledTime<poll)return;poll=Time.unscaledTime+.2f;int current=equipment.Cash;if(current>previousCash)Notify("CASH RECEIVED  +$"+(current-previousCash));pendingCashDelta+=current-previousCash;previousCash=current;if(pendingCashDelta!=0&&Time.unscaledTime>=cashFloatAt){FloatCash(pendingCashDelta);pendingCashDelta=0;cashFloatAt=Time.unscaledTime+.7f;}bool near=MiningProduction.Contains(workbench.zone,player.transform.position);if(near&&!insideWorkbench&&!BlocksInput&&!player.InputBlocked)Open("upgrades");insideWorkbench=near;Refresh();}
  public void Open(string target){if(Bulldozer.Services.QuarryServiceOverlay.BlocksInput||player.ExcavationInputBlocked||CommonUI.Instance&&CommonUI.Instance.BlocksGameplayInput)return;if(target=="shop")Bulldozer.Services.QuarryFunnel.Once("store_opened");if(!modal.gameObject.activeSelf){previousTimeScale=Time.timeScale;Time.timeScale=0;player.CancelMining();player.touchControls.Move=Vector2.zero;player.touchControls.Sprinting=false;}CancelUpgradeMotion();page=target;settingsPage.SetActive(target=="settings");pausePage.SetActive(target=="pause");upgradePage.SetActive(target=="upgrades");inventoryPage.SetActive(target=="inventory");confirmationPage.SetActive(target=="confirmation");if(shopPage)shopPage.SetActive(target=="shop");if(privacyPage)privacyPage.SetActive(target=="privacy");if(tasksPage){tasksPage.SetActive(target=="tasks");if(target=="tasks")FindFirstObjectByType<QuarryOptionalTasks>()?.Refresh();}performanceOptions.SetActive(false);modalTitle.text=target=="tasks"?"QUARRY TASKS":target=="shop"?"QUARRY STORE":target=="privacy"?"PRIVACY CHOICES":target=="confirmation"?"RESET SETTINGS?":target=="upgrades"?"EQUIPMENT UPGRADES":target=="inventory"?"WORKSITE INVENTORY":target=="pause"?"SHIFT PAUSED":"SETTINGS";LayoutSheet(target);modal.Open();feedback.Play();Refresh();}
  public void Close(){CancelUpgradeMotion();feedback.Play();modal.Close();}
  void ReleasePause(){player.SuppressInputUntilRelease();Time.timeScale=previousTimeScale;page="";player.touchControls.Move=Vector2.zero;}
  public void SetVolume(float v){PlayerPrefs.SetFloat(QuarryUIFeedback.PreferencePrefix+"Volume",v);PlayerPrefs.Save();QuarryUIFeedback.ApplySettings();}
  public void TogglePerformance(){performanceOptions.transform.SetAsLastSibling();performanceOptions.SetActive(!performanceOptions.activeSelf);feedback.Play();}
  public void SetPerformance(int mode){PlayerPrefs.SetInt(QuarryUIFeedback.PreferencePrefix+"Performance",mode);PlayerPrefs.Save();QuarryUIFeedback.ApplySettings();performanceOptions.SetActive(false);feedback.Play();Refresh();}
  public void ResetSettings(){foreach(var key in new[]{"Sound","Volume","Vibration","Performance","AutoLowFps"})PlayerPrefs.DeleteKey(QuarryUIFeedback.PreferencePrefix+key);PlayerPrefs.Save();QuarryUIFeedback.ApplySettings();if(QuarryFrameRateGuard.Instance)QuarryFrameRateGuard.Instance.Restart();volume.SetValueWithoutNotify(.8f);soundToggle.Refresh();vibrationToggle.Refresh();Open("settings");Notify("SETTINGS RESTORED");}
  public void OpenPrivacyPolicy(){feedback.Play();var s=Bulldozer.Services.QuarryOnlineServices.Instance;if(s&&s.settings&&System.Uri.TryCreate(s.settings.privacyPolicyUrl,System.UriKind.Absolute,out var url)&&url.Scheme=="https")Application.OpenURL(url.AbsoluteUri);else Notify("PRIVACY POLICY UNAVAILABLE");}
  public void RestorePurchases(){feedback.Play();var store=Bulldozer.Services.QuarryStore.Instance;if(!store){Notify("STORE UNAVAILABLE - TRY AGAIN LATER");return;}store.Restore();Notify("RESTORING PURCHASES...");}
  public void SelectStorage(int value){storage=value;feedback.Play();Refresh();}
  int displayedCash=int.MinValue;
  readonly int[] inventoryTotals=new int[12];
  public void Refresh(){
   if(!equipment)return;
   int current=equipment.Cash;
   if(current!=displayedCash){
    // Earnings count up with a punch; spending snaps so prices never look wrong.
    bool earned=displayedCash!=int.MinValue&&current>displayedCash&&isActiveAndEnabled;displayedCash=current;cashTween?.Kill();
    if(earned){int from=shownCash;cashTween=DOTween.To(()=>from,v=>{from=v;shownCash=v;cash.text="$"+v;},current,.6f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);if(cashPunch){cashPunch.DOKill(true);cashPunch.DOPunchScale(Vector3.one*.12f,.35f,5,.5f).SetUpdate(true);}}
    else{shownCash=current;cash.text="$"+current;}
   }
   if(upgradeBadge){bool affordable=CanAfford(equipment.DamageLevel,10,equipment.DamageCost,current)||CanAfford(equipment.CapacityLevel,15,equipment.CapacityCost,current)||CanAfford(equipment.SpeedLevel,5,equipment.SpeedCost,current)||equipment.CartUnlocked&&CanAfford(equipment.CartLevel,Bulldozer.Player.Persistence.QuarryBalance.CartMaxLevel,equipment.CartCost,current);if(upgradeBadge.activeSelf!=affordable)upgradeBadge.SetActive(affordable);}
   // Hidden panels must not copy save data, build inventory arrays or rebuild labels.
   if(!modal.gameObject.activeSelf)return;
   if(settingsPage.activeSelf)performanceLabel.text=QuarryUIFeedback.PerformanceMode==1?"BALANCED  /  60 FPS":QuarryUIFeedback.PerformanceChosen?"BATTERY SAVER  /  30 FPS":"AUTO  /  30 FPS";
   if(inventoryPage.activeSelf)RefreshInventory();
   if(upgradePage.activeSelf)RefreshUpgrades();
  }
  static bool CanAfford(int level,int limit,int cost,int cash)=>level<limit&&cash>=cost;
  void RefreshInventory(){
   var s=equipment.State;Array.Clear(inventoryTotals,0,inventoryTotals.Length);int count=0;
   void Count(int[] items){foreach(int id in items)if(id>=0&&id<inventoryTotals.Length){inventoryTotals[id]++;count++;}}
   if(storage==0)Count(s.items);else if(storage==1){Count(s.backpackItems);Count(s.barrowItems);}else if(storage==2){Count(s.refineryInput);Count(s.refineryOutput);}else{Count(s.loadingQueue);Count(s.truckItems);}
   string name=storage==0?(equipment.UsingWheelbarrow?"CART":"BACKPACK"):storage==1?"PARKED STORAGE":storage==2?"REFINERY":"LOADING & TRUCK";
   inventorySummary.text=name+"  /  "+count+" ITEMS";
   for(int i=0;i<6;i++)inventoryCounts[i].text=inventoryTotals[i]+" RAW   /   "+inventoryTotals[i+6]+" REFINED";
   inventoryFooter.text="Carrying "+equipment.CargoCount+" / "+equipment.Capacity+"    |    Loose stones: "+s.groundDrops.Length+"    |    Deliveries: "+s.trucksCompleted;
  }
  // Level, max level and price of upgrade row i (0 pickaxe, 1 rack, 2 speed, 3 cart).
  void Upgrade(int i,out int level,out int limit,out int cost){
   switch(i){
    case 0:level=equipment.DamageLevel;limit=10;cost=equipment.DamageCost;break;
    case 1:level=equipment.CapacityLevel;limit=15;cost=equipment.CapacityCost;break;
    case 2:level=equipment.SpeedLevel;limit=5;cost=equipment.SpeedCost;break;
    default:level=equipment.CartLevel;limit=Bulldozer.Player.Persistence.QuarryBalance.CartMaxLevel;cost=equipment.CartCost;break;
   }
  }
  void RefreshUpgrades(){
   upgradeFooter.text="Purchases save immediately. Your upgrades carry into every excavation.";
   for(int i=0;i<buyButtons.Length;i++){
    if(i==CartRow&&!equipment.CartUnlocked)continue;
    Upgrade(i,out int level,out int limit,out int cost);
    bool max=level>=limit;buyButtons[i].interactable=!max;
    upgradePrices[i].text=max?"MAX LEVEL":"$"+cost+(equipment.Cash<cost?"  /  NEED CASH":"  /  UPGRADE");
    if(valueTweens[i]==null||!valueTweens[i].IsActive())upgradeValues[i].text=i==0?"POWER  "+equipment.Damage+(max?"":"  >  "+equipment.NextDamage):i==1?"CAPACITY  "+(5+equipment.CapacityLevel)+(max?"":"  >  "+(6+equipment.CapacityLevel)):i==2?"MOVE SPEED  "+Mathf.RoundToInt(equipment.MovementMultiplier*100)+"%"+(max?"":"  >  "+Mathf.RoundToInt((equipment.MovementMultiplier+.08f)*100)+"%"):"CAPACITY  "+equipment.CartCapacity+(max?"":"  >  "+Bulldozer.Player.Persistence.QuarryBalance.CartCapacity(equipment.CartLevel+1));
   }
  }

  float UpgradeValue(int i)=>i==0?equipment.Damage:i==1?5+equipment.CapacityLevel:i==2?equipment.MovementMultiplier*100:equipment.CartCapacity;
  public bool Purchase(int index){if(index<0||index>=buyButtons.Length||Time.unscaledTime<nextFeedback[index])return false;nextFeedback[index]=Time.unscaledTime+.3f;/* Buying works from anywhere: the HUD UPGRADE button and the workbench open the same sheet. */float before=UpgradeValue(index);int cashBefore=equipment.Cash;bool ok=index==CartRow?equipment.TryUpgradeCart():index==2?equipment.TryUpgradeSpeed():equipment.TryUpgrade(index==1);if(!ok){Error(index);if(!string.IsNullOrEmpty(equipment.SaveError))Notify("SAVE FAILED - PURCHASE CANCELLED");else{Upgrade(index,out int level,out int limit,out int cost);if(level<limit&&equipment.Cash<cost){ShowLowCash(cost-equipment.Cash);PulseStoreButton();}}return false;}previousCash=equipment.Cash;FloatCash(equipment.Cash-cashBefore);cardTweens[index]?.Kill();iconTweens[index]?.Kill();valueTweens[index]?.Kill();upgradeCards[index].color=new Color(1,.78f,.40f);cardTweens[index]=upgradeCards[index].DOColor(Color.white,.35f).SetUpdate(true);upgradeIcons[index].localScale=Vector3.one;iconTweens[index]=DOTween.Sequence().SetUpdate(true).Append(upgradeIcons[index].DOScale(1.04f,.125f)).Append(upgradeIcons[index].DOScale(1,.125f));float after=UpgradeValue(index);valueTweens[index]=DOTween.To(()=>before,x=>{before=x;upgradeValues[index].text=(index==2?"MOVE SPEED  ":index==CartRow?"CAPACITY  ":"UPGRADED  ")+x.ToString("0")+(index==2?"%":"");},after,.25f).SetUpdate(true).SetEase(Ease.Linear);feedback.Play(1);Notify(index==0?"PICKAXE UPGRADED":index==1?"CARGO RACK UPGRADED":index==2?"MOVEMENT SPEED UPGRADED":"CART UPGRADED");Refresh();return true;}
  void CancelUpgradeMotion(){for(int i=0;i<buyButtons.Length;i++){cardTweens[i]?.Kill();iconTweens[i]?.Kill();priceTweens[i]?.Kill();valueTweens[i]?.Kill();upgradeCards[i].color=Color.white;upgradeIcons[i].localScale=Vector3.one;upgradePrices[i].color=new Color(.1f,.12f,.13f);if(priceHomes!=null)upgradePrices[i].rectTransform.anchoredPosition=priceHomes[i];}}
  void Error(int i){priceTweens[i]?.Kill();upgradePrices[i].rectTransform.anchoredPosition=priceHomes[i];upgradePrices[i].color=new Color(.5f,.13f,.10f);priceTweens[i]=DOTween.Sequence().SetUpdate(true).Append(upgradePrices[i].rectTransform.DOShakeAnchorPos(.18f,new Vector2(4,0),8,0,false,true)).Join(upgradePrices[i].DOColor(new Color(.1f,.12f,.13f),.3f)).OnComplete(()=>upgradePrices[i].rectTransform.anchoredPosition=priceHomes[i]);feedback.Play(2);}
  public void Notify(string message){if(notices.Count<32)notices.Enqueue(message);if(noticeTween==null||!noticeTween.IsActive())NextNotice();}
  void NextNotice(){if(notices.Count==0){noticeTween=null;notification.gameObject.SetActive(false);return;}notificationText.text=notices.Dequeue();notification.gameObject.SetActive(true);notification.alpha=0;notificationRect.anchoredPosition=noticeHome+Vector2.up*36;notificationRect.localScale=Vector3.one*.85f;noticeTween=DOTween.Sequence().SetUpdate(true).Append(notification.DOFade(1,.18f)).Join(notificationRect.DOAnchorPos(noticeHome,.38f).SetEase(Ease.OutBack)).Join(notificationRect.DOScale(1,.38f).SetEase(Ease.OutBack)).AppendInterval(1.8f).Append(notification.DOFade(0,.22f)).Join(notificationRect.DOAnchorPos(noticeHome+Vector2.up*20,.22f)).OnComplete(NextNotice);}
  void OnDisable(){noticeTween?.Kill();notices.Clear();for(int i=0;i<buyButtons.Length;i++){cardTweens[i]?.Kill();iconTweens[i]?.Kill();priceTweens[i]?.Kill();valueTweens[i]?.Kill();}if(modal&&modal.gameObject.activeSelf){modal.gameObject.SetActive(false);Time.timeScale=previousTimeScale;}if(Instance==this)Instance=null;}
 }
}






