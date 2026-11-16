using UnityEngine;

namespace ProjectShift
{
    public enum FormationKind { Compact, Line, Wedge }

    public static class FormationController
    {
        // (앞뒤, 좌우). 첫 9명은 두 날개, 증원 병력은 삼각형의 내부를 채운다.
        private static readonly Vector2[] WedgeSlots =
        {
            new(2, 0), new(1, -0.5f), new(1, 0.5f),
            new(0, -1), new(0, 1), new(-1, -1.5f), new(-1, 1.5f),
            new(-2, -2), new(-2, 2),
            new(0, 0), new(-1, -0.5f), new(-1, 0.5f),
            new(-2, 0), new(-2, -1), new(-2, 1), new(1, 0)
        };

        public static Vector3 GetSlot(FormationKind kind, int index, int count, float spacing)
        {
            if (kind == FormationKind.Wedge)
            {
                Vector2 slot = WedgeSlots[index];
                // +Z는 타일 위쪽 변의 중앙 방향이다. 날개 폭을 확보해 내부 증원이 겹치지 않게 한다.
                return new Vector3(slot.y * 1.6f, 0f, slot.x) * spacing;
            }

            int columns = kind == FormationKind.Line
                ? Mathf.CeilToInt(count / 2f)
                : Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / columns);
            int rank = index / columns;
            int rowSize = Mathf.Min(columns, count - rank * columns);
            return new Vector3(index % columns - (rowSize - 1) * 0.5f, 0f,
                (rows - 1) * 0.5f - rank) * spacing;
        }
    }
}
