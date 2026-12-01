using DG.Tweening;
using UnityEngine;

namespace Bulldozer.UI
{
    // Attention badge: pops in, pulses, and nudges its button every few seconds while visible.
    public sealed class QuarryBadgePulse : MonoBehaviour
    {
        public RectTransform nudge;
        public float nudgeEvery=3.5f;
        Sequence loop;
        void OnEnable()
        {
            var rect=(RectTransform)transform;rect.localScale=Vector3.zero;
            loop=DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(rect.DOScale(1,.35f).SetEase(Ease.OutBack,3))
                .Append(rect.DOScale(1.18f,.3f).SetEase(Ease.InOutSine).SetLoops(4,LoopType.Yoyo));
            if(nudge)loop.Append(nudge.DOPunchRotation(new Vector3(0,0,12),.45f,8,.6f));
            loop.AppendInterval(nudgeEvery).SetLoops(-1,LoopType.Restart);
        }
        void OnDisable(){loop?.Kill();loop=null;transform.localScale=Vector3.one;if(nudge)nudge.localRotation=Quaternion.identity;}
    }
}
