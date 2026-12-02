using UnityEngine;
using DG.Tweening;
using Bulldozer.Player.Persistence;

namespace Bulldozer.Player
{
    // HUD shows one bonus at a time (the first unfinished task, then the contract).
    // The full list lives on the QUARRY TASKS sheet, opened by tapping the bonus row.
    public sealed class QuarryOptionalTasks : MonoBehaviour
    {
        public MinerEquipment equipment;
        [Header("Tasks sheet (full list)")]
        public TMPro.TMP_Text shiftLabel,title;
        public TMPro.TMP_Text contractLabel,milestoneLabel;
        public TMPro.TMP_Text[] rows;
        [Header("HUD bonus row (one task)")]
        public RectTransform card;
        public CanvasGroup focusGroup;
        public TMPro.TMP_Text focusLabel;
        public RectTransform focusFill;
        public UnityEngine.UI.Button focusButton;
        public TMPro.TMP_Text focusReward;
        [Tooltip("Pooled label that flies from the bonus row to the cash counter when a bonus pays.")]
        public TMPro.TMP_Text flyLabel;
        public RectTransform flyTarget;
        float shownProgress=-1;int shownFocus=-2;Vector2 cardHome;bool cardHomeKnown;Tween fillTween,slideTween;Sequence fly;
        float poll,celebrateUntil;
        int previousMask,lastRound=-1,lastReward;
        bool previousContract,announced;
        Tween rewardPulse;
        public int FocusIndex{get;private set;}=-1;
        public bool FocusVisible=>focusGroup&&focusGroup.gameObject.activeSelf;
        void Start()
        {
            var s=equipment.Snapshot;previousMask=s.taskClaimedMask;previousContract=s.contractClaimed;lastRound=s.roundIndex;
            if(card)rewardPulse=card.DOPunchScale(Vector3.one*.06f,.35f,4,.4f).SetAutoKill(false).Pause().SetUpdate(true).SetLink(gameObject);
            if(focusButton)focusButton.onClick.AddListener(()=>Bulldozer.UI.QuarryGameUI.Instance?.Open("tasks"));
            Refresh();
        }
        void Update()
        {
            if(Time.unscaledTime>=poll){poll=Time.unscaledTime+.25f;Refresh();}
            // The shift condition is announced once per round instead of occupying the HUD.
            if(!announced&&Time.timeSinceLevelLoad>1.5f){var ui=Bulldozer.UI.QuarryGameUI.Instance;if(ui){announced=true;ui.Notify(Shift(equipment.Snapshot));}}
        }
        static string Shift(MiningSnapshot s)=>s.roundIndex==0&&s.damageLevel>0?"FIRST SHIFT: upgrades carry into every round":QuarryBalance.Shift(s.roundIndex);
        public void Refresh()
        {
            var s=equipment.Snapshot;
            if(lastRound!=s.roundIndex){previousMask=s.taskClaimedMask;previousContract=s.contractClaimed;lastRound=s.roundIndex;celebrateUntil=0;}
            int earned=0;
            for(int i=0;i<3;i++)if((s.taskClaimedMask&(1<<i))!=0&&(previousMask&(1<<i))==0)earned+=OptionalTaskRules.Reward(s.roundIndex,i);
            if(s.contractClaimed&&!previousContract)earned+=QuarryProgressionRules.Reward(s);
            if(earned>0){lastReward=earned;celebrateUntil=Time.unscaledTime+2;rewardPulse?.Restart();Bulldozer.UI.QuarryAudio.PlayUI(Bulldozer.UI.QuarryAudio.UiCue.Cash);Fly("+$"+earned);Bulldozer.Services.QuarryFunnel.Send("task_bonus_paid",earned);}
            previousMask=s.taskClaimedMask;previousContract=s.contractClaimed;
            bool complete=s.taskClaimedMask==7;
            // Full list for the tasks sheet. Hidden pages skip the string work.
            if(title&&title.isActiveAndEnabled)
            {
                if(contractLabel)contractLabel.text="SPECIAL CONTRACT  "+(s.contractClaimed?"[PAID]":"+$"+QuarryProgressionRules.Reward(s))+"\n"+QuarryProgressionRules.ContractName(s.contractKind)+"  "+s.contractProgress+"/"+QuarryProgressionRules.Target(s);
                if(milestoneLabel)milestoneLabel.text=QuarryProgressionRules.Phase(s.roundIndex)+"\n"+QuarryProgressionRules.Milestone(s);
                shiftLabel.text=Shift(s);
                title.text=complete?"ALL OPTIONAL TASKS COMPLETE":"OPTIONAL TASKS  /  AUTO REWARDS";
                for(int i=0;i<3;i++)
                {
                    bool done=(s.taskClaimedMask&(1<<i))!=0;int target=OptionalTaskRules.Target(s.roundIndex,i);
                    rows[i].gameObject.SetActive(true);
                    rows[i].text=(done?"[DONE]  ":"")+OptionalTaskRules.Label(s.roundIndex,i)+"  "+Mathf.Min(target,OptionalTaskRules.Progress(s,i))+"/"+target+"  +$"+OptionalTaskRules.Reward(s.roundIndex,i);
                    rows[i].color=done?new Color(.55f,.95f,.7f):Color.white;
                }
            }
            RefreshFocus(s);
        }
        void RefreshFocus(MiningSnapshot s)
        {
            if(!focusGroup)return;
            // The first shift teaches the loop through the foreman guide alone.
            bool learning=s.roundIndex==0&&s.trucksCompleted==0;
            int focus=-1;for(int i=0;i<3&&focus<0;i++)if((s.taskClaimedMask&(1<<i))==0)focus=i;
            if(focus<0&&!s.contractClaimed)focus=3;
            bool celebrating=Time.unscaledTime<celebrateUntil;
            bool show=!learning&&!s.roundBonusClaimed&&(focus>=0||celebrating);
            if(focusGroup.gameObject.activeSelf!=show)focusGroup.gameObject.SetActive(show);
            FocusIndex=show?focus:-1;if(!show)return;
            string text,reward;float progress;int key=celebrating?-1:focus;
            if(celebrating){text="<color=#7CF08A>BONUS PAID!</color>";reward="+$"+lastReward;progress=1;}
            else if(focus<3){int target=OptionalTaskRules.Target(s.roundIndex,focus),value=Mathf.Min(target,OptionalTaskRules.Progress(s,focus));text=OptionalTaskRules.Label(s.roundIndex,focus)+"  <color=#F5C04A>"+value+"/"+target+"</color>";reward="+$"+OptionalTaskRules.Reward(s.roundIndex,focus);progress=target>0?(float)value/target:0;}
            else{int target=QuarryProgressionRules.Target(s),value=Mathf.Min(target,s.contractProgress);text=QuarryProgressionRules.ContractName(s.contractKind)+"  <color=#F5C04A>"+value+"/"+target+"</color>";reward="+$"+QuarryProgressionRules.Reward(s);progress=target>0?(float)value/target:0;}
            if(!focusReward)text+="  <color=#7CF08A>"+reward+"</color>";else if(focusReward.text!=reward)focusReward.text=reward;
            if(focusLabel.text!=text)focusLabel.text=text;
            progress=Mathf.Clamp01(progress);
            if(key!=shownFocus)
            {
                // A new task slides in from the left; its bar starts empty.
                bool first=shownFocus==-2;shownFocus=key;shownProgress=-1;
                if(card&&!first&&!celebrating){if(!cardHomeKnown){cardHome=card.anchoredPosition;cardHomeKnown=true;}slideTween?.Kill();card.anchoredPosition=cardHome+Vector2.left*80;slideTween=card.DOAnchorPos(cardHome,.4f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);}
                if(focusFill&&!celebrating){var reset=focusFill.anchorMax;reset.x=0;focusFill.anchorMax=reset;}
            }
            if(focusFill&&!Mathf.Approximately(progress,shownProgress))
            {
                bool grew=shownProgress>=0&&progress>shownProgress;shownProgress=progress;
                fillTween?.Kill();fillTween=DOTween.To(()=>focusFill.anchorMax.x,x=>{var m=focusFill.anchorMax;m.x=x;focusFill.anchorMax=m;},progress,.35f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
                if(grew&&focusLabel){focusLabel.transform.DOKill(true);focusLabel.transform.DOPunchScale(Vector3.one*.08f,.25f,4,.5f).SetUpdate(true);}
            }
        }
        // One reusable label, no allocations per payout.
        void Fly(string text)
        {
            if(!flyLabel||!flyTarget||!card||!card.gameObject.activeInHierarchy)return;
            fly?.Kill();var rect=flyLabel.rectTransform;flyLabel.text=text;flyLabel.gameObject.SetActive(true);
            rect.position=focusReward?focusReward.rectTransform.position:card.position;rect.localScale=Vector3.one*.6f;flyLabel.alpha=1;
            fly=DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(rect.DOScale(1.25f,.22f).SetEase(Ease.OutBack))
                .Append(rect.DOMove(flyTarget.position,.55f).SetEase(Ease.InCubic)).Join(rect.DOScale(.7f,.55f))
                .Append(flyLabel.DOFade(0,.12f)).OnComplete(()=>flyLabel.gameObject.SetActive(false));
        }
        void OnDestroy(){rewardPulse?.Kill();fillTween?.Kill();slideTween?.Kill();fly?.Kill();}
    }
}
