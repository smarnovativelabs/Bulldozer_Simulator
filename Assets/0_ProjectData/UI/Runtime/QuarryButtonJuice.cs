using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bulldozer.UI
{
    // Press feedback for any button: squash on touch, springy release. Scale only, so layout and
    // batching are untouched; one tween per press, nothing runs while idle.
    [DisallowMultipleComponent]
    public sealed class QuarryButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Range(.7f,1)] public float pressedScale=.92f;
        Selectable selectable;
        Vector3 rest=Vector3.one;
        bool pressed;
        void Awake(){selectable=GetComponent<Selectable>();rest=transform.localScale;}
        public void OnPointerDown(PointerEventData eventData)
        {
            if(selectable&&!selectable.IsInteractable())return;
            pressed=true;DOTween.Kill(this);transform.DOScale(rest*pressedScale,.07f).SetId(this).SetUpdate(true).SetLink(gameObject);
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            if(!pressed)return;pressed=false;
            DOTween.Kill(this);transform.DOScale(rest,.28f).SetEase(Ease.OutBack,3f).SetId(this).SetUpdate(true).SetLink(gameObject);
        }
        void OnDisable(){pressed=false;DOTween.Kill(this);transform.localScale=rest;}
    }
}
