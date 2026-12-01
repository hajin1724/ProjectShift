using UnityEngine;

namespace ProjectShift
{
    // CastleDefense의 확인된 통로만 연결한다. 새 지형 생성/격자 A*/NavMesh 없이 작은 경유점 목록을 사용한다.
    public sealed class CastleApproachRoutes : MonoBehaviour
    {
        public static CastleApproachRoutes Active { get; private set; }
        [SerializeField] private LayerMask obstacles = 256;
        [SerializeField] private Vector3[] points = {
            new(-17,0,-15), new(0,0,-15), new(17,0,-15),
            new(-17,0,0), new(17,0,0), new(-17,0,15), new(0,0,15), new(17,0,15),
            new(0,0,12), new(0,0,8), new(0,0,-8),
            new(-10,0,0), new(10,0,0),
            new(-8,0,-6), new(8,0,-6), new(-8,0,6), new(8,0,6),
            new(-4,0,0), new(4,0,0), new(0,0,-4), new(0,0,4)
        };
        private void OnEnable() => Active = this;
        private void OnDisable() { if (Active == this) Active = null; }
        public bool Clear(Vector3 a, Vector3 b, float radius)
        {
            Vector3 up = Vector3.up * radius, d = b-a;
            if (Physics.CheckCapsule(b-up,b+up,radius,obstacles,QueryTriggerInteraction.Ignore)) return false;
            return d.sqrMagnitude < 0.0001f || !Physics.CapsuleCast(a-up,a+up,radius,d.normalized,d.magnitude,obstacles,QueryTriggerInteraction.Ignore);
        }
        public bool TryNext(Vector3 start, Vector3 goal, float radius, out Vector3 next)
        {
            next = goal;
            if (Clear(start,goal,radius)) return true;
            int n=points.Length;
            var nodes=new Vector3[n]; var distance=new float[n]; var first=new int[n]; var visited=new bool[n];
            for(int i=0;i<n;i++){
                nodes[i]=points[i]; nodes[i].y=start.y; first[i]=i;
                float gap=Vector3.Distance(start,nodes[i]);
                distance[i]=gap>0.1f && Clear(start,nodes[i],radius)?gap:float.PositiveInfinity;
            }
            // 소수의 경유점만 최단 거리 순서로 확인한다. 연결 구간은 실제 Collider로 검증한다.
            float best=float.PositiveInfinity; int result=-1;
            for(int pass=0;pass<n;pass++){
                int current=-1;float nearest=float.PositiveInfinity;
                for(int i=0;i<n;i++)if(!visited[i]&&distance[i]<nearest){nearest=distance[i];current=i;}
                if(current<0||nearest>=best)break;visited[current]=true;
                if(Clear(nodes[current],goal,radius)){
                    float total=nearest+Vector3.Distance(nodes[current],goal);
                    if(total<best){best=total;result=first[current];}
                }
                for(int j=0;j<n;j++){
                    if(visited[j])continue;float cost=nearest+Vector3.Distance(nodes[current],nodes[j]);
                    if(cost>=distance[j]||!Clear(nodes[current],nodes[j],radius))continue;
                    distance[j]=cost;first[j]=first[current];
                }
            }
            if(result<0)return false;next=nodes[result];return true;
        }
        private void OnDrawGizmosSelected(){Gizmos.color=Color.cyan;foreach(var point in points)Gizmos.DrawWireSphere(point+Vector3.up*.48f,.24f);}
    }
}
