using UnityEngine;

namespace ProjectShift
{
    // 테스트 씬 전용. 전투 AI에 붙이지 않는다.
    public sealed class ArcherSocketTestPanel : MonoBehaviour
    {
        public SocketBowShooter shooter;
        public Transform target;
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 330, 150), GUI.skin.box);
            GUILayout.Label("Goblin Archer · Socket Test");
            GUILayout.Label("Shoot clip: " + (shooter.ShootClipReady ? "connected" : "MISSING (rig-only FBX)"));
            if (GUILayout.Button("Test visual projectile (no animation / damage)")) shooter.DebugLaunchVisualArrow(target);
            if (GUILayout.Button("Try actual Shoot animation")) shooter.TryShoot(target);
            GUILayout.Label("Released arrows: " + shooter.ReleasedArrowCount);
            GUILayout.EndArea();
        }
    }
}
