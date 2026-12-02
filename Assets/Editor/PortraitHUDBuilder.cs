using System.Collections.Generic;
using System.Linq;
using Bulldozer.Player;
using Bulldozer.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Re-runnable portrait (720x1280) layout for the gameplay HUD and the modal pages in 1_Gameplay.
//  Top:    pause | cash | settings, excavation progress bar, foreman objective card + one bonus row.
//  Bottom: floating joystick, bag + upgrades buttons above the cart action button.
//  Modal:  680-wide bottom sheet; every page is laid out for 620 units of width.
// Art comes from the existing UI sprite sheets so a supplied sheet can re-skin it later.
public static class PortraitHUDBuilder
{
    const string GameplaySheet="Assets/0_ProjectData/UI/SpriteSheets/01_Gameplay_Spritesheet_2048.png";
    const string PanelSheet="Assets/0_ProjectData/UI/SpriteSheets/03_Extra_Panels_Icons_Spritesheet_2048.png";
    const string BoldFont="Assets/0_ProjectData/UI/Fonts/Barlow_Condensed/BarlowCondensed-Bold SDF.asset";
    const float Margin=20;
    static Dictionary<string,Sprite> gameplay,panels;
    static TMP_FontAsset bold;

    [MenuItem("Bulldozer/Build Portrait HUD")]
    public static void Build()
    {
        var ui=Object.FindFirstObjectByType<QuarryGameUI>(FindObjectsInactive.Include);
        var guidance=Object.FindFirstObjectByType<QuarryGuidance>(FindObjectsInactive.Include);
        var tasks=Object.FindFirstObjectByType<QuarryOptionalTasks>(FindObjectsInactive.Include);
        var rounds=Object.FindFirstObjectByType<ExcavationRounds>(FindObjectsInactive.Include);
        if(!ui||!guidance||!tasks||!rounds){Debug.LogError("Open Assets/0_ProjectData/0_Scenes/1_Gameplay.unity first.");return;}
        gameplay=AssetDatabase.LoadAllAssetsAtPath(GameplaySheet).OfType<Sprite>().ToDictionary(s=>s.name);
        panels=AssetDatabase.LoadAllAssetsAtPath(PanelSheet).OfType<Sprite>().ToDictionary(s=>s.name);
        bold=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFont);
        var root=ui.transform;
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject,"Build portrait HUD");
        var safe=(RectTransform)root.Find("SafeArea");

        // ---------- Top row: pause | cash | settings (compact, nothing touches the screen edges) ----------
        var toolbar=(RectTransform)safe.Find("Quarry Toolbar");
        TopStretch(toolbar,-Margin,72);
        var pause=(RectTransform)toolbar.Find("pause");var settings=(RectTransform)toolbar.Find("settings");
        IconButton(pause,new Vector2(0,1),Vector2.zero,72);IconButton(settings,new Vector2(1,1),Vector2.zero,72);
        var cashHeader=(RectTransform)safe.Find("Cash Header");
        // One top row: pause | cash + excavation chip | settings. Cash sits left of centre, the chip right of it.
        // Sized from the screen edges, not the centre, so it fits narrow (652) and wide (720+) canvases alike.
        Anchor(cashHeader,new Vector2(0,1),new Vector2(0,1),new Vector2(Margin+84,-Margin),new Vector2(186,72));
        // Cash amount centred in the pill; equal side margins keep it clear of the note icon.
        var cashText=ui.cash;if(cashText){var r=cashText.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);r.offsetMin=new Vector2(52,6);r.offsetMax=new Vector2(-52,-6);cashText.alignment=TextAlignmentOptions.Center;cashText.enableAutoSizing=true;cashText.fontSizeMin=18;cashText.fontSizeMax=36;}
        var cashIcon=cashHeader.Find("Cash icon") as RectTransform;if(cashIcon){cashIcon.anchoredPosition=new Vector2(10,-15);cashIcon.sizeDelta=new Vector2(44,38);}

        // ---------- Objective HUD group (fades out while a sheet is open) ----------
        var hud=Container(safe,"Objective HUD");
        var dialog=guidance.dialog;
        hud.SetSiblingIndex(dialog.parent==safe?dialog.GetSiblingIndex():safe.Find("RewardCoins").GetSiblingIndex()+1);
        var hudGroup=Get<CanvasGroup>(hud);
        hudGroup.blocksRaycasts=true;hudGroup.interactable=true;hudGroup.alpha=1;

        // Excavation chip: centred, 400 wide, title left, count right, bar underneath.
        var progress=Child(hud,"Round Progress");
        progress.anchorMin=new Vector2(0,1);progress.anchorMax=new Vector2(1,1);progress.pivot=new Vector2(.5f,1);progress.localScale=Vector3.one;
        progress.offsetMin=new Vector2(Margin+84+186+10,-Margin-5-62);progress.offsetMax=new Vector2(-(Margin+84),-Margin-5);
        var chipImage=Get<Image>(progress);Sliced(chipImage,gameplay["BadgeWide"],2.4f);chipImage.raycastTarget=false;
        var track=Child(progress,"Track");track.anchorMin=new Vector2(0,0);track.anchorMax=new Vector2(1,0);track.pivot=new Vector2(.5f,0);track.offsetMin=new Vector2(14,11);track.offsetMax=new Vector2(-14,25);
        var trackImage=Get<Image>(track);Sliced(trackImage,gameplay["BarTrack"],5.5f);trackImage.raycastTarget=false;
        var fill=progress.Find("Fill") as RectTransform;if(fill)fill.SetParent(track,false);else fill=Child(track,"Fill");
        fill.anchorMin=Vector2.zero;fill.anchorMax=new Vector2(.4f,1);fill.pivot=new Vector2(0,.5f);fill.offsetMin=new Vector2(2,2);fill.offsetMax=new Vector2(-2,-2);
        var fillImage=Get<Image>(fill);Sliced(fillImage,gameplay["BarAmber"],6f);fillImage.raycastTarget=false;
        var roundLabel=rounds.roundLabel;roundLabel.transform.SetParent(progress,false);
        TopBand(roundLabel.rectTransform,16,8,30);Text(roundLabel,19,Color.white,TextAlignmentOptions.MidlineLeft);roundLabel.enableAutoSizing=false;roundLabel.text="EXCAVATION <color=#F5C04A>1</color>";
        var roundCount=Get<TextMeshProUGUI>(Child(progress,"Count"));TopBand(roundCount.rectTransform,16,8,30);Text(roundCount,18,new Color(.86f,.9f,.92f),TextAlignmentOptions.MidlineRight);roundCount.text="0 / 24";
        var layout=root.GetComponent<QuarryHUDLayout>();if(layout){var so=new SerializedObject(layout);so.FindProperty("roundLabel").objectReferenceValue=null;so.ApplyModifiedProperties();}

        // Foreman objective card: left aligned, 540 wide, goal icon on a steel disc.
        dialog.SetParent(hud,false);
        dialog.anchorMin=dialog.anchorMax=new Vector2(0,1);dialog.pivot=new Vector2(0,1);
        dialog.sizeDelta=new Vector2(540,126);dialog.anchoredPosition=new Vector2(Margin,-110);
        var dialogImage=dialog.GetComponent<Image>();if(dialogImage)Sliced(dialogImage,gameplay["Header"],1.6f);
        var accent=dialog.Find("Accent");if(accent)accent.gameObject.SetActive(false);
        var disc=Child(dialog,"Goal Disc");Anchor(disc,new Vector2(0,.5f),new Vector2(.5f,.5f),new Vector2(58,0),new Vector2(64,64));disc.SetSiblingIndex(1);
        var discImage=Get<Image>(disc);discImage.sprite=gameplay["JoystickThumb"];discImage.type=Image.Type.Simple;discImage.preserveAspect=true;discImage.color=Color.white;discImage.raycastTarget=false;
        var icon=Get<Image>(Child(disc,"Goal Icon"));Anchor(icon.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(44,44));
        icon.sprite=gameplay["Pickaxe"];icon.preserveAspect=true;icon.raycastTarget=false;icon.color=Color.white;
        var heading=guidance.heading;var headingRect=heading.rectTransform;
        headingRect.anchorMin=new Vector2(0,1);headingRect.anchorMax=new Vector2(1,1);headingRect.pivot=new Vector2(0,1);
        headingRect.offsetMin=new Vector2(128,-52);headingRect.offsetMax=new Vector2(-18,-16);heading.enableAutoSizing=true;heading.fontSizeMin=15;heading.fontSizeMax=24;
        var body=guidance.message.rectTransform;
        body.anchorMin=new Vector2(0,1);body.anchorMax=new Vector2(1,1);body.pivot=new Vector2(0,1);
        body.offsetMin=new Vector2(128,-112);body.offsetMax=new Vector2(-18,-54);guidance.message.fontSize=17;guidance.message.enableAutoSizing=true;guidance.message.fontSizeMin=13;guidance.message.fontSizeMax=17;
        var guideSo=new SerializedObject(guidance);
        guideSo.FindProperty("goalIcon").objectReferenceValue=icon;guideSo.FindProperty("expandedHeight").floatValue=126;guideSo.FindProperty("collapsedHeight").floatValue=80;guideSo.FindProperty("headingInset").floatValue=16;
        // Goal order: Mine, PickUp, Refine, Collect, Load, Upgrade, Finished, Return.
        SetArray(guideSo.FindProperty("goalSprites"),gameplay["Pickaxe"],gameplay["Basket"],gameplay["Rock"],gameplay["Ingot"],gameplay["Cart"],gameplay["Upgrade"],gameplay["Check"],gameplay["Home"]);
        guideSo.ApplyModifiedProperties();

        // One bonus task hangs under the card: cash icon, task + count, green reward pill, thin bar.
        var bonus=Child(dialog,"Bonus Task");
        bonus.anchorMin=bonus.anchorMax=new Vector2(0,0);bonus.pivot=new Vector2(0,1);
        bonus.sizeDelta=new Vector2(470,54);bonus.anchoredPosition=new Vector2(0,-8);
        var bonusImage=Get<Image>(bonus);Sliced(bonusImage,gameplay["BadgeWide"],2.6f);bonusImage.raycastTarget=true;
        var bonusGroup=Get<CanvasGroup>(bonus);bonusGroup.ignoreParentGroups=true;bonusGroup.blocksRaycasts=true;bonusGroup.interactable=true;bonusGroup.alpha=1;
        var bonusButton=Get<Button>(bonus);bonusButton.targetGraphic=bonusImage;
        var bonusIcon=Get<Image>(Child(bonus,"Cash Icon"));Anchor(bonusIcon.rectTransform,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(12,2),new Vector2(42,36));
        bonusIcon.sprite=gameplay["Cash"];bonusIcon.preserveAspect=true;bonusIcon.raycastTarget=false;
        var bonusTrack=Child(bonus,"Track");bonusTrack.anchorMin=new Vector2(0,0);bonusTrack.anchorMax=new Vector2(1,0);bonusTrack.pivot=new Vector2(.5f,0);bonusTrack.offsetMin=new Vector2(62,8);bonusTrack.offsetMax=new Vector2(-112,16);
        var bonusTrackImage=Get<Image>(bonusTrack);Sliced(bonusTrackImage,gameplay["BarTrack"],9f);bonusTrackImage.raycastTarget=false;
        var bonusFill=Child(bonusTrack,"Fill");bonusFill.anchorMin=Vector2.zero;bonusFill.anchorMax=new Vector2(.3f,1);bonusFill.offsetMin=new Vector2(1,1);bonusFill.offsetMax=new Vector2(-1,-1);
        var bonusFillImage=Get<Image>(bonusFill);Sliced(bonusFillImage,gameplay["BarGreen"],10f);bonusFillImage.raycastTarget=false;
        var bonusLabel=Get<TextMeshProUGUI>(Child(bonus,"Label"));var bonusLabelRect=bonusLabel.rectTransform;
        bonusLabelRect.anchorMin=Vector2.zero;bonusLabelRect.anchorMax=Vector2.one;bonusLabelRect.offsetMin=new Vector2(62,16);bonusLabelRect.offsetMax=new Vector2(-112,-4);
        Text(bonusLabel,20,Color.white,TextAlignmentOptions.MidlineLeft);bonusLabel.enableAutoSizing=true;bonusLabel.fontSizeMin=13;bonusLabel.fontSizeMax=20;bonusLabel.text="Break rocks  <color=#F5C04A>0/6</color>";
        var pill=Child(bonus,"Reward");Anchor(pill,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-10,0),new Vector2(92,38));
        var pillImage=Get<Image>(pill);Sliced(pillImage,gameplay["GreenButton"],3.4f);pillImage.raycastTarget=false;
        var reward=Get<TextMeshProUGUI>(Child(pill,"Value"));Stretch(reward.rectTransform);Text(reward,22,Color.white,TextAlignmentOptions.Center);reward.text="+$30";

        var oldChevron=bonus.Find("More");if(oldChevron)Undo.DestroyObjectImmediate(oldChevron.gameObject);

        // A pooled "+$30" label flies from the reward pill to the cash counter when a bonus pays.
        var flyLabel=Get<TextMeshProUGUI>(Child(hud,"Bonus Fly"));flyLabel.transform.SetAsLastSibling();
        Anchor(flyLabel.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(160,48));
        Text(flyLabel,34,new Color(.5f,1f,.45f),TextAlignmentOptions.Center);flyLabel.text="+$30";
        var flyGroup=flyLabel.GetComponent<CanvasGroup>();if(!flyGroup)flyGroup=Undo.AddComponent<CanvasGroup>(flyLabel.gameObject);flyGroup.ignoreParentGroups=true;flyGroup.blocksRaycasts=false;
        flyLabel.gameObject.SetActive(false);

        // Toasts drop in under the objective stack, on the amber strip.
        var notification=ui.notification.transform as RectTransform;
        Anchor(notification,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-312),new Vector2(460,60));
        var noteImage=notification.GetComponent<Image>();if(noteImage)Sliced(noteImage,gameplay["StripAmber"],2.4f);
        if(ui.notificationText){ui.notificationText.color=new Color(.17f,.1f,.02f);ui.notificationText.font=bold;ui.notificationText.fontSharedMaterial=bold.material;ui.notificationText.enableAutoSizing=true;ui.notificationText.fontSizeMin=12;ui.notificationText.fontSizeMax=22;ui.notificationText.overflowMode=TextOverflowModes.Ellipsis;ui.notificationText.rectTransform.sizeDelta=new Vector2(420,48);}
        var successToast=guidance.completionLabel?guidance.completionLabel.rectTransform:null;
        if(successToast)Anchor(successToast,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-380),new Vector2(440,40));

        // ---------- Bottom: bag + upgrades above the cart action ----------
        var action=(RectTransform)safe.Find("Wheelbarrow Action");
        Anchor(action,new Vector2(1,0),new Vector2(1,0),new Vector2(-Margin,28),new Vector2(270,72));action.pivot=new Vector2(1,0);action.anchoredPosition=new Vector2(-Margin,28);
        var actionLabel=action.GetComponentInChildren<TMP_Text>(true);if(actionLabel){actionLabel.enableAutoSizing=true;actionLabel.fontSizeMin=14;actionLabel.fontSizeMax=26;}
        var bag=(RectTransform)(safe.Find("inventory")??toolbar.Find("inventory"));var upgrades=(RectTransform)(safe.Find("upgrades")??toolbar.Find("upgrades"));
        bag.SetParent(safe,false);upgrades.SetParent(safe,false);
        bag.SetSiblingIndex(action.GetSiblingIndex()+1);upgrades.SetSiblingIndex(bag.GetSiblingIndex()+1);
        IconButton(upgrades,new Vector2(1,0),new Vector2(-Margin,134),80);
        IconButton(bag,new Vector2(1,0),new Vector2(-Margin-96,134),80);
        ButtonCaption(upgrades,"UPGRADE");ButtonCaption(bag,"BAG");
        var badge=Child(upgrades,"Affordable Badge");Anchor(badge,new Vector2(1,1),new Vector2(1,1),new Vector2(10,10),new Vector2(32,32));
        var badgeImage=Get<Image>(badge);Sliced(badgeImage,gameplay["SquareRed"],3.5f);badgeImage.raycastTarget=false;
        var badgeText=Get<TextMeshProUGUI>(Child(badge,"Mark"));Stretch(badgeText.rectTransform);Text(badgeText,22,Color.white,TextAlignmentOptions.Center);badgeText.text="!";
        var pulse=Get<QuarryBadgePulse>(badge);pulse.nudge=upgrades;
        badge.gameObject.SetActive(false);

        // Rewired references for the new chip, card, bonus row and cash punch.
        var roundsChip=new SerializedObject(rounds);roundsChip.FindProperty("roundCount").objectReferenceValue=roundCount;roundsChip.FindProperty("roundChip").objectReferenceValue=progress;roundsChip.ApplyModifiedProperties();
        var uiPunch=new SerializedObject(ui);uiPunch.FindProperty("cashPunch").objectReferenceValue=cashHeader;uiPunch.FindProperty("adIcon").objectReferenceValue=panels["Play"];uiPunch.ApplyModifiedProperties();
        var tasksFly=new SerializedObject(tasks);tasksFly.FindProperty("focusReward").objectReferenceValue=reward;tasksFly.FindProperty("flyLabel").objectReferenceValue=flyLabel;tasksFly.FindProperty("flyTarget").objectReferenceValue=cashHeader;tasksFly.ApplyModifiedProperties();

        // ---------- Tasks sheet page (the full list) ----------
        var modal=ui.modal;var panel=modal.panel;
        var tasksPage=Child(panel,"Tasks");Page(tasksPage);tasksPage.SetSiblingIndex(panel.Find("Privacy").GetSiblingIndex()+1);
        var oldCard=safe.Find("Optional Quarry Tasks");
        void Move(TMP_Text text,float y,float height,float size){if(!text)return;text.transform.SetParent(tasksPage,false);var r=text.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(620,height);text.fontSize=size;text.enableAutoSizing=true;text.fontSizeMax=size;text.fontSizeMin=13;text.alignment=TextAlignmentOptions.MidlineLeft;}
        Move(tasks.shiftLabel,0,34,22);Move(tasks.title,-46,30,18);
        for(int i=0;i<tasks.rows.Length;i++)Move(tasks.rows[i],-86-i*46,40,22);
        Move(tasks.contractLabel,-236,64,20);Move(tasks.milestoneLabel,-318,64,20);
        var help=Get<TextMeshProUGUI>(Child(tasksPage,"Tasks help"));Move(help,-400,56,16);help.color=new Color(.62f,.67f,.7f);
        help.text="Bonuses pay automatically when a task is finished. Your active bonus is shown under the foreman card.";
        if(oldCard&&oldCard.childCount==0)Undo.DestroyObjectImmediate(oldCard.gameObject);

        var tasksSo=new SerializedObject(tasks);
        tasksSo.FindProperty("card").objectReferenceValue=bonus;
        tasksSo.FindProperty("focusGroup").objectReferenceValue=bonusGroup;
        tasksSo.FindProperty("focusLabel").objectReferenceValue=bonusLabel;
        tasksSo.FindProperty("focusFill").objectReferenceValue=bonusFill;
        tasksSo.FindProperty("focusButton").objectReferenceValue=bonusButton;
        tasksSo.ApplyModifiedProperties();
        var roundsSo=new SerializedObject(rounds);roundsSo.FindProperty("roundFill").objectReferenceValue=fill;roundsSo.ApplyModifiedProperties();
        var uiSo=new SerializedObject(ui);uiSo.FindProperty("tasksPage").objectReferenceValue=tasksPage.gameObject;uiSo.FindProperty("upgradeBadge").objectReferenceValue=badge.gameObject;uiSo.ApplyModifiedProperties();

        // ---------- Modal: bottom sheet ----------
        var fit=(RectTransform)panel.parent;
        fit.anchorMin=fit.anchorMax=fit.pivot=new Vector2(.5f,0);fit.anchoredPosition=new Vector2(0,Margin);fit.sizeDelta=new Vector2(680,600);
        var fitter=fit.GetComponent<QuarryPanelFit>();if(fitter){fitter.design=new Vector2(680,600);EditorUtility.SetDirty(fitter);}
        panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);panel.anchoredPosition=Vector2.zero;panel.sizeDelta=new Vector2(680,600);
        Size(panel,"Heading",560,56);Size(panel,"Amber rule",612,2);
        var modalSo=new SerializedObject(modal);modalSo.FindProperty("sheet").objectReferenceValue=fit;modalSo.FindProperty("dimAlpha").floatValue=.6f;
        // Sheets cover the bottom buttons; the bonus row ignores its parent group, so it is listed itself.
        var bagGroup=Get<CanvasGroup>(bag);var upgradesGroup=Get<CanvasGroup>(upgrades);
        SetArray(modalSo.FindProperty("hideWhileOpen"),hudGroup,bonusGroup,bagGroup,upgradesGroup);modalSo.ApplyModifiedProperties();
        var presentedSo=new SerializedObject(rounds);SetArray(presentedSo.FindProperty("hideWhilePresented"),hudGroup,bagGroup,upgradesGroup);presentedSo.ApplyModifiedProperties();
        // Tapping the dimmed game closes the sheet.
        var dimButton=Get<Button>(modal.dim.transform);dimButton.transition=Selectable.Transition.None;dimButton.targetGraphic=modal.dim;
        if(dimButton.onClick.GetPersistentEventCount()==0)UnityEventTools.AddPersistentListener(dimButton.onClick,ui.Close);

        LayoutPages(panel);

        // Settings: no analytics/consent toggles and no reset; privacy policy link + restore purchases only.
        var settingsPage=panel.Find("Settings");
        var reset=settingsPage.Find("Reset settings");if(reset)reset.gameObject.SetActive(false);
        var policy=(RectTransform)settingsPage.Find("Privacy");
        Rewire(policy.GetComponent<Button>(),ui.OpenPrivacyPolicy);SetLabel(policy,"PRIVACY POLICY");
        var restore=settingsPage.Find("Restore Purchases") as RectTransform;
        if(!restore){restore=(RectTransform)Object.Instantiate(policy.gameObject,settingsPage).transform;restore.name="Restore Purchases";Undo.RegisterCreatedObjectUndo(restore.gameObject,"Restore Purchases");}
        Rewire(restore.GetComponent<Button>(),ui.RestorePurchases);SetLabel(restore,"RESTORE PURCHASES");
        Place(settingsPage,"Privacy",0,-330,300,58);Size(settingsPage,"Privacy/Label",284,50);
        Place(settingsPage,"Restore Purchases",320,-330,300,58);Size(settingsPage,"Restore Purchases/Label",284,50);
        foreach(var name in new[]{"Privacy/Label","Restore Purchases/Label"}){var l=settingsPage.Find(name) as RectTransform;if(l){l.anchorMin=l.anchorMax=l.pivot=new Vector2(.5f,.5f);l.anchoredPosition=Vector2.zero;var t=l.GetComponent<TMP_Text>();if(t)t.alignment=TextAlignmentOptions.Center;}}
        Place(settingsPage,"Auto-save",0,-404,620,44);var saved=settingsPage.Find("Auto-save")?.GetComponent<TMP_Text>();if(saved){saved.text="Settings save automatically.";saved.alignment=TextAlignmentOptions.Center;}
        // The store's privacy button also opens the policy instead of the consent page.
        var shopPrivacy=panel.Find("Shop/Privacy") as RectTransform;if(shopPrivacy){Rewire(shopPrivacy.GetComponent<Button>(),ui.OpenPrivacyPolicy);SetLabel(shopPrivacy,"PRIVACY POLICY");}

        // Grab handle reads as a sheet; rows of every page stagger in.
        var grab=Child(panel,"Grab Handle");Anchor(grab,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-10),new Vector2(70,7));
        var grabImage=Get<Image>(grab);grabImage.sprite=null;grabImage.color=new Color(1,1,1,.22f);grabImage.raycastTarget=false;
        var pageList=new List<Object>();
        foreach(Transform page in panel){if(page.name=="Heading"||page.name=="Close"||page.name=="Amber rule"||page.name=="Grab Handle")continue;pageList.Add(page);foreach(Transform row in page)Get<CanvasGroup>(row);}
        var staggerSo=new SerializedObject(modal);SetArray(staggerSo.FindProperty("staggerPages"),pageList.ToArray());staggerSo.ApplyModifiedProperties();

        // Press squash on every button except the self-pulsing reward button and the dim catcher.
        foreach(var button in root.GetComponentsInChildren<Button>(true))
        {
            if(button.name=="Next Excavation"||button.transform==modal.dim.transform||button.transform.IsChildOf(safe.Find("UpgradePanel")))continue;
            Get<QuarryButtonJuice>(button.transform);
        }
        foreach(var button in panel.GetComponentsInChildren<Button>(true))foreach(var label in button.GetComponentsInChildren<TMP_Text>(true)){if(!label.enableAutoSizing){label.fontSizeMax=label.fontSize;label.fontSizeMin=13;label.enableAutoSizing=true;}}

        // Store copy must match how ads actually run (timed interstitials during play, not between rounds).
        var removeAdsText=panel.Find("Shop/Remove Ads/Description")?.GetComponent<TMP_Text>();
        if(removeAdsText)removeAdsText.text="One-time purchase. Removes the automatic ads that play during your shifts.";

        // Art for the runtime services overlay (internet gate, purchase status, ad countdown, reward button).
        const string ArtPath="Assets/Resources/QuarryOverlayArt.asset";
        var overlayArt=AssetDatabase.LoadAssetAtPath<Bulldozer.Services.QuarryOverlayArt>(ArtPath);
        if(!overlayArt){overlayArt=ScriptableObject.CreateInstance<Bulldozer.Services.QuarryOverlayArt>();AssetDatabase.CreateAsset(overlayArt,ArtPath);}
        overlayArt.boldFont=bold;overlayArt.bodyFont=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/0_ProjectData/UI/Fonts/Barlow/Barlow-Medium SDF.asset");
        overlayArt.panel=panels["PanelSquare"];overlayArt.button=panels["AmberButton"];overlayArt.strip=gameplay["StripAmber"];
        overlayArt.warning=panels["Warning"];overlayArt.spinner=panels["Reset"];overlayArt.play=panels["Play"];
        overlayArt.panelMultiplier=1;overlayArt.buttonMultiplier=1;overlayArt.stripMultiplier=2.4f;
        EditorUtility.SetDirty(overlayArt);AssetDatabase.SaveAssets();

        // Cinematic letterbox for guidance camera shots: above the HUD, below sheets and the scene fade.
        var cinematic=Object.FindFirstObjectByType<QuarryCameraGuidance>(FindObjectsInactive.Include);
        if(cinematic)
        {
            RectTransform Bar(string name,bool top)
            {
                var bar=Child(root,name);bar.SetSiblingIndex(safe.GetSiblingIndex()+1);
                bar.anchorMin=new Vector2(0,top?1:0);bar.anchorMax=new Vector2(1,top?1:0);bar.pivot=new Vector2(.5f,top?1:0);
                bar.sizeDelta=new Vector2(0,100);bar.anchoredPosition=new Vector2(0,top?100:-100);bar.localScale=Vector3.one;
                var image=Get<Image>(bar);image.sprite=null;image.color=new Color(.02f,.02f,.03f,1);image.raycastTarget=false;
                bar.gameObject.SetActive(false);return bar;
            }
            var bottomBar=Bar("Letterbox Bottom",false);var topBar=Bar("Letterbox Top",true);
            var camSo=new SerializedObject(cinematic);
            camSo.FindProperty("letterboxTop").objectReferenceValue=topBar;camSo.FindProperty("letterboxBottom").objectReferenceValue=bottomBar;
            camSo.FindProperty("letterboxHeight").floatValue=100;
            var moveGroup=Get<CanvasGroup>(safe.Find("Move"));moveGroup.blocksRaycasts=true;
            SetArray(camSo.FindProperty("hideDuringShot"),moveGroup,bag.GetComponent<CanvasGroup>(),upgrades.GetComponent<CanvasGroup>(),Get<CanvasGroup>(action));
            // Longer, softer blends and a slightly longer intro flight read as cinematic rather than snappy.
            camSo.FindProperty("blendSeconds").floatValue=1f;camSo.FindProperty("holdSeconds").floatValue=2.2f;
            camSo.FindProperty("introRevealSeconds").floatValue=3.2f;camSo.FindProperty("introReturnSeconds").floatValue=1.6f;
            camSo.ApplyModifiedProperties();
        }

        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        Debug.Log("Portrait HUD built in "+ui.gameObject.scene.path);
    }

    static void LayoutPages(RectTransform panel)
    {
        foreach(Transform page in panel){if(page.name=="Heading"||page.name=="Close"||page.name=="Amber rule"||page.name=="Grab Handle")continue;Page((RectTransform)page);}
        var settings=panel.Find("Settings");
        Size(settings,"Sound",620,68);Size(settings,"Vibration",620,68);
        Place(settings,"Volume",250,-72,360,56);Size(settings,"Volume/Track",360,12);Size(settings,"Volume/Fill Area",360,12);
        Size(settings,"Performance",340,50);Size(settings,"Performance/Label",316,42);Size(settings,"Performance/Value",300,44);
        Size(settings,"Options",340,100);Size(settings,"Options/Option 0",340,48);Size(settings,"Options/Option 1",340,48);Size(settings,"Options/Option 0/Label",316,40);Size(settings,"Options/Option 1/Label",316,40);
        Place(settings,"Privacy",370,-330,250,52);Size(settings,"Privacy/Label",234,44);
        Place(settings,"Auto-save",0,-392,620,60);

        var pause=panel.Find("Pause");
        Size(pause,"Pause body",570,80);Place(pause,"Shop",110,-315,400,62);

        var upgrades=panel.Find("Upgrades");
        foreach(var row in new[]{"PICKAXE","CARGO RACK","PLAYER SPEED"})
        {
            Size(upgrades,row,620,106);Size(upgrades,row+"/Name",230,35);Size(upgrades,row+"/Value",240,35);
            Size(upgrades,row+"/Buy",220,64);Size(upgrades,row+"/Buy/Label",196,56);Size(upgrades,row+"/Buy/Price",196,52);
        }
        Size(upgrades,"Upgrade help",610,64);

        var inventory=panel.Find("Inventory");
        string[] tabs={"CARRYING","PARKED","REFINERY","LOADING"};
        for(int i=0;i<tabs.Length;i++){Place(inventory,tabs[i],i*157,0,149,40);Size(inventory,tabs[i]+"/Label",135,32);}
        Size(inventory,"Storage",610,35);
        for(int i=0;i<6;i++)
        {
            string ore="Ore "+i;Place(inventory,ore,(i%2)*318,-90-(i/2)*104,302,96);
            Size(inventory,ore+"/Ore name",220,45);Place(inventory,ore+"/Counts",12,-64,280,28);
        }
        Place(inventory,"Inventory summary",4,-406,612,60);

        var confirmation=panel.Find("Confirmation");
        Size(confirmation,"Confirmation body",560,140);
        Place(confirmation,"Confirm",0,-240,300,60);Size(confirmation,"Confirm/Label",276,52);
        Place(confirmation,"Cancel",320,-240,300,60);Size(confirmation,"Cancel/Label",276,52);

        var shop=panel.Find("Shop");
        foreach(var (card,x) in new[]{("Remove Ads",0f),("Cash Pack",318f)})
        {
            Place(shop,card,x,0,302,280);Place(shop,card+"/Icon",20,-20,56,56);
            Place(shop,card+"/Offer",88,-24,200,58);AutoSize(shop,card+"/Offer",16);
            Place(shop,card+"/Description",20,-96,262,96);AutoSize(shop,card+"/Description",14);
            Place(shop,card+"/Buy",20,-202,262,58);Size(shop,card+"/Buy/Label",246,50);
        }
        Size(shop,"Store status",620,56);
        Place(shop,"Restore",0,-365,205,56);Size(shop,"Restore/Label",189,48);
        Place(shop,"Retry",215,-365,190,56);Size(shop,"Retry/Label",174,48);
        Place(shop,"Privacy",415,-365,205,56);Size(shop,"Privacy/Label",189,48);

        var privacy=panel.Find("Privacy");
        foreach(var row in new[]{"GAMEPLAY ANALYTICS","CRASH REPORTS","AD ATTRIBUTION"})
        {
            Size(privacy,row,620,80);Size(privacy,row+"/Title",480,32);Size(privacy,row+"/Description",500,44);AutoSize(privacy,row+"/Description",13);
            var toggle=privacy.Find(row+"/Toggle") as RectTransform;if(toggle)toggle.anchoredPosition=new Vector2(520,-8);
        }
        Size(privacy,"Status",620,70);
        Place(privacy,"Ad choices",0,-365,200,56);Size(privacy,"Ad choices/Label",184,48);
        Place(privacy,"Policy",210,-365,200,56);Size(privacy,"Policy/Label",184,48);
        Place(privacy,"Retry",420,-365,200,56);Size(privacy,"Retry/Label",184,48);
    }

    // Keeps every label off the frame of the sprite it sits on. The inset is the sprite's sliced border
    // as drawn (border / pixelsPerUnitMultiplier) plus breathing room; TMP margins add it without moving
    // anchors, and auto-size lets long labels shrink instead of touching the frame.
    [MenuItem("Bulldozer/Pad Text Inside Sprites")]
    public static void PadTextInSprites()
    {
        var ui=Object.FindFirstObjectByType<QuarryGameUI>(FindObjectsInactive.Include);
        if(!ui){Debug.LogError("Open Assets/0_ProjectData/0_Scenes/1_Gameplay.unity first.");return;}
        Undo.RegisterFullObjectHierarchyUndo(ui.gameObject,"Pad text inside sprites");
        int padded=0;
        foreach(var image in ui.GetComponentsInChildren<Image>(true))
        {
            if(!image.sprite||image.type!=Image.Type.Sliced||image.sprite.border==Vector4.zero)continue;
            var frame=image.rectTransform;var area=frame.rect;
            float scale=(image.canvas?image.canvas.referencePixelsPerUnit:100)/image.sprite.pixelsPerUnit/Mathf.Max(.01f,image.pixelsPerUnitMultiplier);
            float side=Mathf.Min(Mathf.Max(image.sprite.border.x,image.sprite.border.z)*scale,area.width*.2f)+12;
            float edge=Mathf.Min(Mathf.Max(image.sprite.border.y,image.sprite.border.w)*scale*.35f,area.height*.15f)+3;
            foreach(Transform child in frame)
            {
                var text=child.GetComponent<TMP_Text>();if(!text)continue;
                var corners=new Vector3[4];text.rectTransform.GetWorldCorners(corners);
                Vector2 min=frame.InverseTransformPoint(corners[0]),max=frame.InverseTransformPoint(corners[2]);
                float left=Mathf.Max(0,side-(min.x-area.xMin)),right=Mathf.Max(0,side-(area.xMax-max.x));
                float bottom=Mathf.Max(0,edge-(min.y-area.yMin)),top=Mathf.Max(0,edge-(area.yMax-max.y));
                var margin=new Vector4(left,top,right,bottom);if(text.margin==margin)continue;
                Undo.RecordObject(text,"Pad text");text.margin=margin;
                if(!text.enableAutoSizing){text.fontSizeMax=text.fontSize;text.fontSizeMin=Mathf.Min(13,text.fontSize);text.enableAutoSizing=true;}
                EditorUtility.SetDirty(text);padded++;
            }
        }
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        Debug.Log("Padded "+padded+" labels inside sliced sprites");
    }

    // ---------- helpers ----------
    static void Rewire(Button button,UnityEngine.Events.UnityAction action)
    {
        if(!button)return;
        for(int i=button.onClick.GetPersistentEventCount()-1;i>=0;i--)UnityEventTools.RemovePersistentListener(button.onClick,i);
        UnityEventTools.AddPersistentListener(button.onClick,action);EditorUtility.SetDirty(button);
    }
    static void SetLabel(Transform button,string text){var label=button.GetComponentInChildren<TMP_Text>(true);if(label)label.text=text;}
    static void SetArray(SerializedProperty array,params Object[] values){array.arraySize=values.Length;for(int i=0;i<values.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=values[i];}
    static void Page(RectTransform page){page.anchorMin=page.anchorMax=page.pivot=new Vector2(0,1);page.anchoredPosition=new Vector2(30,-100);page.sizeDelta=new Vector2(620,470);page.localScale=Vector3.one;}
    static void Size(Transform parent,string path,float w,float h){var r=parent?parent.Find(path) as RectTransform:null;if(!r){Debug.LogWarning("Portrait HUD: missing "+path);return;}r.sizeDelta=new Vector2(w,h);}
    static void Place(Transform parent,string path,float x,float y,float w,float h){var r=parent?parent.Find(path) as RectTransform:null;if(!r){Debug.LogWarning("Portrait HUD: missing "+path);return;}r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);}
    static void AutoSize(Transform parent,string path,float min){var t=parent.Find(path);var text=t?t.GetComponent<TMP_Text>():null;if(!text)return;if(!text.enableAutoSizing)text.fontSizeMax=text.fontSize;text.fontSizeMin=min;text.enableAutoSizing=true;}
    static void TopStretch(RectTransform rect,float y,float height){rect.anchorMin=new Vector2(0,1);rect.anchorMax=new Vector2(1,1);rect.pivot=new Vector2(.5f,1);rect.sizeDelta=new Vector2(-2*Margin,height);rect.anchoredPosition=new Vector2(0,y);rect.localScale=Vector3.one;}
    static void Anchor(RectTransform rect,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size){rect.anchorMin=rect.anchorMax=anchor;rect.pivot=pivot;rect.anchoredPosition=position;rect.sizeDelta=size;rect.localScale=Vector3.one;}
    static void Stretch(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;}
    static void IconButton(RectTransform button,Vector2 corner,Vector2 position,float size)
    {
        Anchor(button,corner,corner,position,new Vector2(size,size));
        foreach(Transform child in button){if(child.name=="Affordable Badge"||child.name=="Caption"||child.name=="Caption Plate")continue;var r=(RectTransform)child;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=Vector2.one*size*.62f;}
    }
    static void TopBand(RectTransform rect,float side,float top,float height){rect.anchorMin=new Vector2(0,1);rect.anchorMax=new Vector2(1,1);rect.pivot=new Vector2(.5f,1);rect.offsetMin=new Vector2(side,-top-height);rect.offsetMax=new Vector2(-side,-top);rect.localScale=Vector3.one;}
    static void ButtonCaption(RectTransform button,string label)
    {
        var old=button.Find("Caption");if(old)Undo.DestroyObjectImmediate(old.gameObject);
        // A small steel tab keeps the caption readable over any ground colour.
        var plate=Child(button,"Caption Plate");Anchor(plate,new Vector2(.5f,0),new Vector2(.5f,1),new Vector2(0,6),new Vector2(96,28));
        var image=Get<Image>(plate);Sliced(image,gameplay["BadgeWide"],5f);image.raycastTarget=false;
        var text=Get<TextMeshProUGUI>(Child(plate,"Text"));Stretch(text.rectTransform);Text(text,16,Color.white,TextAlignmentOptions.Center);text.text=label;
    }
    static void Sliced(Image image,Sprite sprite,float multiplier){image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=multiplier;image.color=Color.white;}
    static void Text(TMP_Text text,float size,Color color,TextAlignmentOptions alignment){text.font=bold;text.fontSharedMaterial=bold.material;text.fontSize=size;text.color=color;text.alignment=alignment;text.richText=true;text.raycastTarget=false;}
    static RectTransform Container(Transform parent,string name){var r=Child(parent,name);Stretch(r);return r;}
    static RectTransform Child(Transform parent,string name)
    {
        var found=parent.Find(name);if(found)return (RectTransform)found;
        var go=new GameObject(name,typeof(RectTransform));Undo.RegisterCreatedObjectUndo(go,name);go.transform.SetParent(parent,false);go.layer=parent.gameObject.layer;return (RectTransform)go.transform;
    }
    static T Get<T>(Transform target) where T:Component{var c=target.GetComponent<T>();return c?c:Undo.AddComponent<T>(target.gameObject);}
}
