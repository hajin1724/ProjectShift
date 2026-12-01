using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectShift.UI
{
    public sealed class ResultPanel : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private TMP_Text title, detail;
        [SerializeField] private Button restartButton, mainMenuButton;
        public event Action RestartRequested;
        public event Action MainMenuRequested;

        private void Awake()
        {
            restartButton.onClick.AddListener(() => RestartRequested?.Invoke());
            mainMenuButton.onClick.AddListener(() => MainMenuRequested?.Invoke());
        }

        public void Show(bool victory)
        {
            title.text = victory ? "방어 성공" : "방어 실패";
            title.color = victory ? new Color32(255, 211, 125, 255) : new Color32(255, 151, 139, 255);
            detail.text = victory ? "8분 생존 완료" : "방어 실패";
            restartButton.gameObject.SetActive(true);
            content.SetActive(true);
        }

        public void Hide() => content.SetActive(false);
    }
}
