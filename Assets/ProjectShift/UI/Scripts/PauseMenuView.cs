using System;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectShift.UI
{
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private Button resumeButton, mainMenuButton;
        public event Action<bool> OpenChanged;
        public event Action MainMenuRequested;

        private void Awake()
        {
            resumeButton.onClick.AddListener(() => SetOpen(false));
            mainMenuButton.onClick.AddListener(() => MainMenuRequested?.Invoke());
        }

        // 게임의 일시정지 정책은 OpenChanged를 구독하는 전투 시스템에서 결정합니다.
        public void SetOpen(bool open)
        {
            if (content.activeSelf == open) return;
            content.SetActive(open);
            OpenChanged?.Invoke(open);
        }
    }
}
