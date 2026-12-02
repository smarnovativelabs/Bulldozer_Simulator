using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using Bulldozer.Player.Persistence;
using Bulldozer.UI;

namespace Bulldozer.Player
{
    public sealed class ExcavationRounds : MonoBehaviour
    {
        public MinerEquipment equipment;
        public MinerController player;
        public MiningProduction production;
        public CanvasGroup completionPanel,fade;
        public TMPro.TMP_Text heading,summary,roundLabel;
        public UnityEngine.UI.Button nextButton;
        [Tooltip("Optional HUD progress fill; its anchorMax.x follows rocks mined.")]
        public RectTransform roundFill;
        public TMPro.TMP_Text roundCount;
        public RectTransform roundChip;
        int shownMined=-1;Tween fillTween;
        [Header("Reward presentation (cosmetic only; the bonus is already saved)")]
        public TMPro.TMP_Text rewardText;
        public TMPro.TMP_Text cashText;
        public RectTransform card,trophy;
        public QuarryConfetti confetti;
        [Min(.1f)] public float countDuration=1.1f;
        [Tooltip("HUD groups faded out while the reward screen is up.")]
        public CanvasGroup[] hideWhilePresented;
        string[] ids;
        float nextPoll;
        bool presented,transitioning;
        Tween panelTween,fadeTween,buttonPulse;
        Sequence rewardSequence;
        public bool Transitioning=>transitioning;
        public long RoundNumber=>(long)equipment.Snapshot.roundIndex+1;
        public bool RewardCountFinished{get;private set;}
        public int DisplayedBonus{get;private set;}
        public int DisplayedCash{get;private set;}
        void Start()
        {
            var state=equipment.Snapshot;
            ids=FindObjectsByType<MineableRock>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(r=>r.Available(state)).Select(r=>r.blockId).Where(id=>!string.IsNullOrEmpty(id)).Distinct().ToArray();
            completionPanel.alpha=0;completionPanel.gameObject.SetActive(false);fade.alpha=0;fade.blocksRaycasts=false;
            nextButton.onClick.AddListener(NextRound);
            Evaluate();
            if(equipment.Snapshot.roundIndex>0&&!presented)
            {
                fade.alpha=1;fade.blocksRaycasts=true;player.ExcavationInputBlocked=true;
                fadeTween=fade.DOFade(0,.4f).SetUpdate(true).SetLink(gameObject).OnComplete(()=>{fade.blocksRaycasts=false;if(!presented)player.ExcavationInputBlocked=false;});
            }
        }
        void Update(){if(Time.unscaledTime>=nextPoll){nextPoll=Time.unscaledTime+.4f;Evaluate();}}
        public bool TryComplete()
        {
            if(transitioning||!ExcavationRules.TryComplete(equipment.Snapshot,ids,out var next))return false;
            return equipment.Commit(next);
        }
        public void Evaluate()
        {
            if(transitioning)return;
            TryComplete();var s=equipment.Snapshot;
            int remaining=ids.Count(id=>System.Array.IndexOf(s.depletedBlocks,id)<0);
            if(roundFill)
            {
                int mined=ids.Length-remaining;
                string title="EXCAVATION <color=#F5C04A>"+((long)s.roundIndex+1)+"</color>",count=mined+" / "+ids.Length;
                if(roundCount){roundLabel.text=title;roundCount.text=count;}else roundLabel.text=title+"   "+count;
                float target=ids.Length>0?(float)mined/ids.Length:1;
                if(shownMined<0){var max=roundFill.anchorMax;max.x=target;roundFill.anchorMax=max;}
                else if(mined!=shownMined)
                {
                    // Each broken rock fills the bar smoothly and bumps the chip.
                    fillTween?.Kill();fillTween=DOTween.To(()=>roundFill.anchorMax.x,x=>{var m=roundFill.anchorMax;m.x=x;roundFill.anchorMax=m;},target,.45f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
                    if(roundChip&&mined>shownMined){roundChip.DOKill(true);roundChip.DOPunchScale(Vector3.one*.07f,.3f,5,.5f).SetUpdate(true);}
                }
                shownMined=mined;
            }
            else roundLabel.text="EXCAVATION "+((long)s.roundIndex+1)+"  |  "+remaining+" ROCKS LEFT";
            if(!s.roundBonusClaimed||!ExcavationRules.Cleared(s,ids)||presented)return;
            presented=true;player.ExcavationInputBlocked=true;player.CancelMining();if(player.touchControls)player.touchControls.Move=Vector2.zero;
            Present(s);
        }
        // Celebration only: the completion bonus was committed by TryComplete before this runs.
        void Present(MiningSnapshot s)
        {
            Bulldozer.Services.QuarryFunnel.ExcavationComplete((long)s.roundIndex+1);
            int bonus=ExcavationRules.Bonus(s.roundIndex),cash=s.coins,startCash=Mathf.Max(0,cash-bonus);
            string round=((long)s.roundIndex+1).ToString();
            bool rich=rewardText&&cashText;
            if(rich)
            {
                heading.text="<size=46%><color=#F5C04A>EXCAVATION "+round+"</color></size>\nCOMPLETE!";
                summary.text="<color=#F5C04A>"+QuarryProgressionRules.Milestone(s)+"</color>\n\n"+QuarryProgressionRules.NextPreview(s)+
                    "\n\n<size=85%><color=#8E9AA0>Cash, equipment and upgrades carry forward.</color></size>";
                SetReward(0);SetCash(startCash);
            }
            else
            {
                heading.text="EXCAVATION "+round+" COMPLETE";
                summary.text="All stone delivered  |  Completion +$"+bonus+"  |  Cash $"+cash+"\n"+QuarryProgressionRules.Milestone(s)+"\n\n"+QuarryProgressionRules.NextPreview(s)+"\n\nCash, equipment and upgrades carry forward.";
            }
            completionPanel.gameObject.SetActive(true);completionPanel.blocksRaycasts=true;completionPanel.interactable=true;completionPanel.alpha=0;
            // A finger still on the joystick must not land on the button while it scales in.
            nextButton.interactable=false;RewardCountFinished=false;
            QuarryAudio.PlayUI(QuarryAudio.UiCue.Celebrate);QuarryHaptics.Play(QuarryHaptics.Kind.Break);
            rewardSequence?.Kill();buttonPulse?.Kill();
            var button=(RectTransform)nextButton.transform;
            rewardSequence=DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            rewardSequence.Append(completionPanel.DOFade(1,.25f));
            if(hideWhilePresented!=null)foreach(var group in hideWhilePresented)if(group){group.DOKill();rewardSequence.Join(group.DOFade(0,.25f));}
            if(card){card.localScale=Vector3.one*.82f;rewardSequence.Join(card.DOScale(1,.45f).SetEase(Ease.OutBack));}
            if(trophy){trophy.localScale=Vector3.zero;rewardSequence.Insert(.15f,trophy.DOScale(1,.5f).SetEase(Ease.OutBack,2.2f));rewardSequence.Insert(.65f,trophy.DOPunchRotation(new Vector3(0,0,10),.5f,6,.6f));}
            heading.transform.localScale=Vector3.one*.6f;rewardSequence.Insert(.1f,heading.transform.DOScale(1,.4f).SetEase(Ease.OutBack));
            if(confetti)rewardSequence.InsertCallback(.12f,confetti.Play);
            if(rich)
            {
                int lastTick=-1;
                rewardSequence.Insert(.45f,DOVirtual.Float(0,1,countDuration,t=>{
                    SetReward(Mathf.RoundToInt(bonus*t));SetCash(startCash+Mathf.RoundToInt((cash-startCash)*t));
                    int tick=Mathf.FloorToInt(t*14);if(tick!=lastTick&&t<1){lastTick=tick;QuarryAudio.PlayUI(QuarryAudio.UiCue.Tick,1+t*.6f);}
                }).SetEase(Ease.OutCubic));
                rewardSequence.InsertCallback(.45f+countDuration,()=>{SetReward(bonus);SetCash(cash);QuarryAudio.PlayUI(QuarryAudio.UiCue.Cash);QuarryHaptics.Play(QuarryHaptics.Kind.Cash);});
                rewardSequence.Insert(.45f+countDuration,rewardText.transform.DOPunchScale(Vector3.one*.18f,.35f,6,.5f));
                rewardSequence.Insert(.45f+countDuration,cashText.transform.DOPunchScale(Vector3.one*.12f,.35f,6,.5f));
            }
            float buttonAt=rich?.45f+countDuration*.6f:.3f;
            button.localScale=Vector3.zero;
            rewardSequence.Insert(buttonAt,button.DOScale(1,.35f).SetEase(Ease.OutBack));
            rewardSequence.InsertCallback(buttonAt+.35f,()=>nextButton.interactable=!transitioning);
            rewardSequence.OnComplete(()=>{
                RewardCountFinished=true;SetReward(bonus);SetCash(cash);
                if(!transitioning)buttonPulse=button.DOScale(1.05f,.55f).SetEase(Ease.InOutSine).SetLoops(-1,LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
            });
            panelTween=rewardSequence;
        }
        void SetReward(int value){DisplayedBonus=value;if(rewardText)rewardText.text="<size=30%><color=#AEB8BC>COMPLETION BONUS</color></size>\n+$"+value;}
        void SetCash(int value){DisplayedCash=value;if(cashText)cashText.text="CASH  $"+value;}
        public void NextRound()
        {
            if(transitioning||!ExcavationRules.TryAdvance(equipment.Snapshot,ids,out var next))return;
            // Durable round state is written before any visual transition or scene reload.
            if(!equipment.Commit(next)){summary.text="Could not save the next excavation. Please retry.\nYour current progress is unchanged.";return;}
            QuarryGameUI.Instance?.feedback.Play();transitioning=true;nextButton.interactable=false;player.ExcavationInputBlocked=true;fade.blocksRaycasts=true;
            buttonPulse?.Kill();rewardSequence?.Complete();
            System.Action proceed=()=>{fadeTween=fade.DOFade(1,.45f).SetUpdate(true).SetLink(gameObject).OnComplete(()=>StartCoroutine(LoadNextScene()));};
            var services=Bulldozer.Services.QuarryOnlineServices.Instance;if(services){services.Event("quarry_round_complete",next.roundIndex);services.RoundBreak(proceed);}else proceed();
        }
        System.Collections.IEnumerator LoadNextScene()
        {
            var ui=CommonUI.Instance;
            // A fast completion can overlap the previous scene's reveal. Wait for its owner.
            while(ui&&ui.SceneLoading.IsLoading)yield return null;
            if(ui&&ui.SceneLoading.isActiveAndEnabled)ui.SceneLoading.TryLoadScene(gameObject.scene.path);
            else SceneManager.LoadSceneAsync(gameObject.scene.path);
        }
        void OnDestroy(){panelTween?.Kill();fadeTween?.Kill();buttonPulse?.Kill();rewardSequence?.Kill();fillTween?.Kill();if(player)player.ExcavationInputBlocked=false;}
    }
}
