using UnityEngine;

namespace ProjectShift
{
    public sealed class RangedAnimationRelay : MonoBehaviour
    {
        public RangedAttack Owner { get; set; }
        public void ReleaseRangedArrow() { if (Owner != null) Owner.TryRelease(); }
    }
}
