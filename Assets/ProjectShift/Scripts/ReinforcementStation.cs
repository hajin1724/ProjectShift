using UnityEngine;
namespace ProjectShift
{
    public sealed class ReinforcementStation : MonoBehaviour
    {
        [SerializeField] private Transform spawnPoint,exitPoint,zone;
        [SerializeField] private Animator doorAnimator;
        [SerializeField,Min(.1f)] private float secondsPerSoldier=10;
        [SerializeField,Min(.1f)] private float zoneRadius=3;
        [SerializeField] private DefenseBattle battle;
        public Squad Current {get;private set;}
        public float Progress=>Mathf.Clamp01(progress/secondsPerSoldier);
        private float progress,closeAt,spawnAt;
        private bool opening;
        private void Start() { if (battle == null) battle = FindAnyObjectByType<DefenseBattle>(); }
        private bool Eligible(Squad s)=>s!=null&&s.isActiveAndEnabled&&s.Living.Count>0&&s.Living.Count<s.Capacity&&s.IsStationary&&!s.HasArrivals&&Vector3.Distance(s.Center,zone.position)<=zoneRadius;
        private void Update()
        {
            if(Time.deltaTime<=0)return;
            if(doorAnimator!=null && closeAt>0 && Time.time>=closeAt){doorAnimator.Play("Close",0,0);closeAt=0;}
            if(battle.Phase!=DefensePhase.Defending){Cancel();return;}
            if(Current!=null&&!Eligible(Current)){Cancel();return;}
            if(Current==null){foreach(var s in Squad.Active)if(Eligible(s)&&(Current==null||s.Number<Current.Number))Current=s;if(Current==null)return;}
            if(opening)
            {
                if(Time.time<spawnAt)return;
                // 생성은 부대에 즉시 등록된다. 이후 이동/취소해도 소유권은 부대가 유지한다.
                Current.ReinforceFrom(spawnPoint.position,exitPoint.position);
                opening=false;progress=0;closeAt=Time.time+1.5f;Current=null;return;
            }
            progress+=Time.deltaTime;
            if(progress<secondsPerSoldier)return;
            opening=true;spawnAt=Time.time+.45f;
            if(doorAnimator!=null)doorAnimator.Play("Open",0,0);
        }
        private void Cancel(){Current=null;progress=0;opening=false;if(doorAnimator!=null&&closeAt==0){doorAnimator.Play("Close",0,0);closeAt=Time.time+.5f;}}
    }
}

