using System.Linq;
using Bulldozer.Player;
using Bulldozer.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Re-runnable layout for the Excavation Complete reward screen in 1_Gameplay.
// Art comes from the existing 03 panel sheet (one texture), so swapping the sheet re-skins it.
public static class ExcavationRewardBuilder
{
    const string Sheet="Assets/0_ProjectData/UI/SpriteSheets/03_Extra_Panels_Icons_Spritesheet_2048.png";
    const string BoldFont="Assets/0_ProjectData/UI/Fonts/Barlow_Condensed/BarlowCondensed-Bold SDF.asset";

    [MenuItem("Bulldozer/Build Excavation Reward Screen")]
    public static void Build()
    {
        var rounds=Object.FindFirstObjectByType<ExcavationRounds>(FindObjectsInactive.Include);
        if(!rounds){Debug.LogError("Open Assets/0_ProjectData/0_Scenes/1_Gameplay.unity first.");return;}
        var sprites=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s=>s.name);
        var bold=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFont);
        if(!bold||!sprites.ContainsKey("PanelHeader")||!sprites.ContainsKey("AmberButton")||!sprites.ContainsKey("Trophy")){Debug.LogError("Reward screen art or font missing.");return;}

        var overlay=(RectTransform)rounds.completionPanel.transform;
        var root=overlay.GetComponentInParent<Canvas>(true).rootCanvas.transform;
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject,"Build excavation reward screen");

        // Above the whole HUD (toolbar, cash, guidance, tasks) but below the scene transition fade.
        if(overlay.parent!=root)overlay.SetParent(root,false);
        var fade=rounds.fade.transform;
        overlay.SetSiblingIndex(fade.GetSiblingIndex());
        if(overlay.GetSiblingIndex()>fade.GetSiblingIndex())overlay.SetSiblingIndex(fade.GetSiblingIndex());
        Stretch(overlay);
        overlay.GetComponent<Image>().color=new Color(.01f,.015f,.02f,.8f);

        var card=(RectTransform)overlay.Find("Completion Card");
        var cardImage=card.GetComponent<Image>();
        Sliced(cardImage,sprites["PanelHeader"],"PanelWide");
        Place(card,0,0,640,760);

        var trophy=Child<Image>(card,"Trophy");
        trophy.sprite=sprites["Trophy"];trophy.type=Image.Type.Simple;trophy.preserveAspect=true;trophy.raycastTarget=false;
        trophy.color=new Color(1f,.82f,.3f);Place(trophy.rectTransform,0,375,132,128);

        var heading=rounds.heading;
        Text(heading,bold,60,Color.white);Place(heading.rectTransform,0,252,600,124);
        heading.text="<size=46%><color=#F5C04A>EXCAVATION 1</color></size>\nCOMPLETE!";

        var reward=Child<TextMeshProUGUI>(card,"Reward");
        Text(reward,bold,78,new Color(.5f,.95f,.45f));Place(reward.rectTransform,0,128,600,124);
        reward.text="<size=30%><color=#AEB8BC>COMPLETION BONUS</color></size>\n+$50";

        var cash=Child<TextMeshProUGUI>(card,"Cash");
        Text(cash,bold,32,new Color(1f,.86f,.36f));Place(cash.rectTransform,0,46,600,44);cash.text="CASH  $0";

        var summary=rounds.summary;
        summary.alignment=TextAlignmentOptions.Center;summary.richText=true;summary.raycastTarget=false;
        summary.color=new Color(.88f,.9f,.92f);summary.enableAutoSizing=true;summary.fontSizeMin=14;summary.fontSizeMax=21;summary.fontSize=21;
        Place(summary.rectTransform,0,-118,580,236);

        var button=(RectTransform)rounds.nextButton.transform;
        Sliced(button.GetComponent<Image>(),sprites["AmberButton"],"AmberButton");Place(button,0,-310,520,104);
        var colors=rounds.nextButton.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1f,.97f,.9f);colors.pressedColor=new Color(.82f,.76f,.66f);colors.selectedColor=Color.white;colors.disabledColor=Color.white;rounds.nextButton.colors=colors;
        var label=button.GetComponentInChildren<TMP_Text>(true);
        Text(label,bold,40,new Color(.17f,.1f,.02f));label.text="NEXT EXCAVATION";Place(label.rectTransform,0,4,500,90);

        // Confetti on its own nested canvas: its per-frame mesh rebuild stays out of the HUD batch.
        var confettiRect=overlay.Find("Confetti") as RectTransform;
        if(!confettiRect){var go=new GameObject("Confetti",typeof(RectTransform));Undo.RegisterCreatedObjectUndo(go,"Confetti");confettiRect=(RectTransform)go.transform;confettiRect.SetParent(overlay,false);}
        confettiRect.SetAsLastSibling();Stretch(confettiRect);
        if(!confettiRect.GetComponent<Canvas>())confettiRect.gameObject.AddComponent<Canvas>();
        var confetti=confettiRect.GetComponent<QuarryConfetti>();if(!confetti)confetti=confettiRect.gameObject.AddComponent<QuarryConfetti>();
        confetti.raycastTarget=false;

        var so=new SerializedObject(rounds);
        so.FindProperty("rewardText").objectReferenceValue=reward;
        so.FindProperty("cashText").objectReferenceValue=cash;
        so.FindProperty("card").objectReferenceValue=card;
        so.FindProperty("trophy").objectReferenceValue=trophy.rectTransform;
        so.FindProperty("confetti").objectReferenceValue=confetti;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(rounds.gameObject.scene);
        Debug.Log("Excavation reward screen built in "+rounds.gameObject.scene.path);
    }

    static void Stretch(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;}
    static void Place(RectTransform rect,float x,float y,float width,float height){rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);rect.localScale=Vector3.one;}
    static void Sliced(Image image,Sprite sprite,string matchSpriteName)
    {
        image.sprite=sprite;image.type=Image.Type.Sliced;image.color=Color.white;image.fillCenter=true;
        // Match the border scale already used by HUD images cut from the same sheet.
        var reference=Object.FindObjectsByType<Image>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(i=>i!=image&&i.sprite&&i.sprite.name==matchSpriteName&&i.sprite.texture==sprite.texture);
        image.pixelsPerUnitMultiplier=reference?reference.pixelsPerUnitMultiplier:1;
    }
    static void Text(TMP_Text text,TMP_FontAsset font,float size,Color color)
    {
        text.font=font;text.fontSharedMaterial=font.material;text.fontSize=size;text.enableAutoSizing=false;text.color=color;
        text.alignment=TextAlignmentOptions.Center;text.richText=true;text.raycastTarget=false;text.lineSpacing=-8;
    }
    static T Child<T>(Transform parent,string name) where T:Component
    {
        var existing=parent.Find(name);
        if(existing){var found=existing.GetComponent<T>();return found?found:existing.gameObject.AddComponent<T>();}
        var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer));Undo.RegisterCreatedObjectUndo(go,name);
        go.transform.SetParent(parent,false);return go.AddComponent<T>();
    }
}
