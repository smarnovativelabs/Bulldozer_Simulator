using UnityEngine;
using DG.Tweening;
namespace Bulldozer.Player
{
    // Small world-space UI. The placeholder Image can be replaced with final artwork.
    public sealed class PlayerCargoBadge : MonoBehaviour
    {
        public MinerEquipment equipment;
        public TMPro.TMP_Text label;
        public UnityEngine.UI.Image icon,fill;
        [Header("Bag full signal")]
        [Tooltip("Seconds between the gentle reminder pulses while the bag stays full.")]
        [Min(.5f)] public float fullPulseInterval=1.6f;
        [Tooltip("Scale bump of the one-off punch when the bag fills up.")]
        public float fullPunch=.35f;
        [Tooltip("Scale bump of each reminder pulse while full.")]
        public float fullPulse=.12f;
        Camera viewCamera;
        int lastCount=-1,lastCapacity=-1;bool lastCart,wasFull;
        Tween pickupPulse,fullTween;
        Vector3 baseScale;float nextFullPulse;
        public bool Full {get;private set;}
        public int FullSignals {get;private set;}
        public int FullReminders {get;private set;}
        void Start()
        {
            baseScale=transform.localScale;
            pickupPulse=label.transform.DOPunchScale(Vector3.one*.045f,.2f,2,.15f).SetAutoKill(false).Pause().SetLink(gameObject);
        }
        void OnDestroy(){pickupPulse?.Kill();fullTween?.Kill();}
        void LateUpdate()
        {
            if(!viewCamera)viewCamera=Camera.main;
            if(viewCamera)transform.rotation=viewCamera.transform.rotation;
            if(!equipment)return;
            int count=equipment.CargoCount,capacity=equipment.Capacity;bool cart=equipment.UsingWheelbarrow;
            Full=count>=capacity;
            // Gentle reminder while full; stops as soon as anything is unloaded.
            if(Full&&wasFull&&Time.unscaledTime>=nextFullPulse){Punch(fullPulse,.4f);FullReminders++;nextFullPulse=Time.unscaledTime+fullPulseInterval;}
            if(count==lastCount&&capacity==lastCapacity&&cart==lastCart)return;
            // The moment the last stone lands: one big bump, a short sound and a tap.
            // Not on load (lastCount<0) or when switching between bag and cart.
            if(Full&&!wasFull&&lastCount>=0&&cart==lastCart&&count>lastCount)
            {
                Punch(fullPunch,.45f);nextFullPulse=Time.unscaledTime+fullPulseInterval;FullSignals++;
                Bulldozer.UI.QuarryAudio.PlayUI(Bulldozer.UI.QuarryAudio.UiCue.Tick,.75f);
                Bulldozer.UI.QuarryHaptics.Play(Bulldozer.UI.QuarryHaptics.Kind.Confirm);
            }
            else if(lastCount>=0&&count>lastCount)pickupPulse?.Restart();
            if(Full&&!wasFull)nextFullPulse=Mathf.Max(nextFullPulse,Time.unscaledTime+fullPulseInterval);
            if(!Full&&wasFull){fullTween?.Kill();transform.localScale=baseScale;}
            wasFull=Full;lastCount=count;lastCapacity=capacity;lastCart=cart;
            label.text=(Full?"FULL ":cart?"CART ":"CARGO ")+count+"/"+capacity;
            var color=Full?new Color(1,.65f,.2f):new Color(.65f,.9f,.8f);
            icon.color=Color.white;fill.color=color;
            fill.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(count/(float)Mathf.Max(1,capacity)),1);
            label.color=Full?color:Color.white;
        }
        void Punch(float amount,float seconds)
        {
            fullTween?.Kill();transform.localScale=baseScale;
            fullTween=transform.DOPunchScale(baseScale*amount,seconds,4,.5f).SetUpdate(true).SetLink(gameObject);
        }
    }
}
