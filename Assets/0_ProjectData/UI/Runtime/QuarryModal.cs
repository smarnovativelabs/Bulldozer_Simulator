using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
namespace Bulldozer.UI {
 // Portrait bottom sheet when `sheet` is set: slides up from the lower edge with a small overshoot,
 // then the open page's rows rise in one after another. HUD groups in hideWhileOpen fade out.
 public sealed class QuarryModal : MonoBehaviour {
  public CanvasGroup panelGroup;public RectTransform panel;public UnityEngine.UI.Image dim;
  [Tooltip("Optional bottom-sheet root. Leave empty for the centred pop-in.")] public RectTransform sheet;
  public CanvasGroup[] hideWhileOpen;
  [Tooltip("Pages whose direct children (rows) stagger in when the sheet opens.")] public RectTransform[] staggerPages;
  [Range(0,1)] public float dimAlpha=.6f;
  Sequence motion;Vector2 sheetHome;bool homeKnown;
  readonly Dictionary<RectTransform,Vector2> rowHomes=new Dictionary<RectTransform,Vector2>();
  readonly List<RectTransform> animatedRows=new List<RectTransform>(24);
  public bool IsOpen{get;private set;}public System.Action Closed;public bool Busy=>motion!=null&&motion.IsActive();
  float Travel=>sheet.rect.height*sheet.localScale.y+80;
  public void Open(){
   motion?.Kill();ResetRows();gameObject.SetActive(true);IsOpen=true;panelGroup.blocksRaycasts=true;panelGroup.interactable=true;dim.raycastTarget=true;
   panelGroup.alpha=0;var c=dim.color;c.a=0;dim.color=c;
   motion=DOTween.Sequence().SetUpdate(true).Append(dim.DOFade(dimAlpha,.18f)).Join(panelGroup.DOFade(1,.15f));
   if(sheet){if(!homeKnown){sheetHome=sheet.anchoredPosition;homeKnown=true;}panel.localScale=Vector3.one;sheet.anchoredPosition=sheetHome-Vector2.up*Travel;motion.Join(sheet.DOAnchorPos(sheetHome,.38f).SetEase(Ease.OutBack,.9f));}
   else{panel.localScale=Vector3.one*.97f;motion.Join(panel.DOScale(1,.22f).SetEase(Ease.OutCubic));}
   Stagger();Hud(0,.15f);
  }
  // Rows of the visible page rise 18 units and fade in, .035s apart. Homes are cached once so an
  // interrupted animation can never leave a row out of place.
  void Stagger(){
   if(staggerPages==null)return;int index=0;
   foreach(var page in staggerPages){
    if(!page||!page.gameObject.activeSelf)continue;
    foreach(Transform child in page){
     var row=child as RectTransform;if(!row||!row.gameObject.activeSelf)continue;
     if(!rowHomes.TryGetValue(row,out var home)){home=row.anchoredPosition;rowHomes[row]=home;}
     var group=row.GetComponent<CanvasGroup>();if(!group)group=row.gameObject.AddComponent<CanvasGroup>();
     animatedRows.Add(row);row.anchoredPosition=home-Vector2.up*18;group.alpha=0;float delay=.12f+index*.035f;index++;
     motion.Insert(delay,row.DOAnchorPos(home,.3f).SetEase(Ease.OutBack));motion.Insert(delay,group.DOFade(1,.2f));
    }
   }
  }
  // For pages that change layout at runtime (the upgrades sheet grows a CART row): the new spot becomes the row's home.
  public void SetRowHome(RectTransform row,Vector2 home){if(!row)return;rowHomes[row]=home;row.anchoredPosition=home;}
  void ResetRows(){foreach(var row in animatedRows){if(!row)continue;row.DOKill();if(rowHomes.TryGetValue(row,out var home))row.anchoredPosition=home;var group=row.GetComponent<CanvasGroup>();if(group){group.DOKill();group.alpha=1;}}animatedRows.Clear();}
  public void Close(){
   if(!gameObject.activeSelf)return;motion?.Kill();ResetRows();IsOpen=false;panelGroup.interactable=false;
   motion=DOTween.Sequence().SetUpdate(true).Append(dim.DOFade(0,.18f));
   if(sheet)motion.Join(sheet.DOAnchorPos(sheetHome-Vector2.up*Travel,.2f).SetEase(Ease.InCubic));
   else motion.Join(panelGroup.DOFade(0,.15f)).Join(panel.DOScale(.97f,.15f));
   motion.OnComplete(()=>{panelGroup.blocksRaycasts=false;dim.raycastTarget=false;gameObject.SetActive(false);Closed?.Invoke();});
   Hud(1,.2f);
  }
  void Hud(float alpha,float time){if(hideWhileOpen==null)return;foreach(var g in hideWhileOpen)if(g){g.DOKill();g.DOFade(alpha,time).SetUpdate(true).SetLink(g.gameObject);}}
  void OnDisable(){
   motion?.Kill();motion=null;ResetRows();panel.localScale=Vector3.one;if(sheet&&homeKnown)sheet.anchoredPosition=sheetHome;
   if(hideWhileOpen!=null)foreach(var g in hideWhileOpen)if(g){g.DOKill();g.alpha=1;}
  }
 }
}
