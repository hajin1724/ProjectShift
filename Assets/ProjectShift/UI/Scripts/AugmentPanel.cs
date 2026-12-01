using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectShift.UI
{
    public sealed class AugmentPanel : MonoBehaviour
    {
        public readonly struct Choice
        {
            public readonly string Id, Name, Description;
            public readonly Sprite Icon;
            public readonly bool Available;

            public Choice(string id, string name, string description, Sprite icon, bool available = true)
            {
                Id = id;
                Name = name;
                Description = description;
                Icon = icon;
                Available = available;
            }
        }

        [Serializable]
        private sealed class Slot
        {
            public Button button;
            public TMP_Text title, description;
            public Image icon, border;
        }

        [SerializeField] private GameObject content;
        [SerializeField] private Slot[] slots;
        private Choice[] choices;
        public event Action<string> Chosen;

        private void Awake()
        {
            choices = new Choice[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                slots[i].button.onClick.AddListener(() => Select(index));
            }
        }

        public void Show(IReadOnlyList<Choice> options)
        {
            if (options == null || options.Count != slots.Length)
                throw new ArgumentException($"증강 선택지는 {slots.Length}개여야 합니다.", nameof(options));

            for (int i = 0; i < slots.Length; i++)
            {
                var choice = options[i];
                choices[i] = choice;
                var slot = slots[i];
                slot.title.text = choice.Name;
                slot.description.text = choice.Description;
                slot.icon.sprite = choice.Icon;
                slot.icon.enabled = choice.Icon != null;
                slot.button.interactable = choice.Available;
                slot.border.color = choice.Available ? new Color32(236, 183, 97, 255) : new Color32(71, 83, 103, 255);
            }
            content.SetActive(true);
        }

        public void Hide() => content.SetActive(false);

        private void Select(int index)
        {
            if (!content.activeSelf || !choices[index].Available) return;
            Hide();
            Chosen?.Invoke(choices[index].Id);
        }
    }
}
