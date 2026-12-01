using UnityEngine;

namespace ProjectShift
{
    public sealed class BattleTile
    {
        public Vector2Int Coordinates { get; }
        public Vector3 Center { get; }
        public bool Walkable { get; set; } = true;

        public BattleTile(Vector2Int coordinates, Vector3 center)
        {
            Coordinates = coordinates;
            Center = center;
        }
    }

    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(BoxCollider), typeof(MeshRenderer))]
    public sealed class BattlefieldGrid : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float tileSize = 5f;
        [SerializeField, Min(1)] private int columns = 6;
        [SerializeField, Min(1)] private int rows = 5;
        [SerializeField] private Vector2Int startTile = new Vector2Int(3, 2);
        public float TileSize => tileSize;
        public Vector3 StartCenter => tiles[Mathf.Clamp(startTile.x, 0, tiles.GetLength(0) - 1),
            Mathf.Clamp(startTile.y, 0, tiles.GetLength(1) - 1)].Center;
        [SerializeField] private Vector2Int[] blockedTiles = new Vector2Int[0];

        public System.Collections.Generic.IEnumerable<BattleTile> Tiles
        {
            get { if (tiles != null) foreach (var tile in tiles) yield return tile; }
        }
        private BattleTile[,] tiles;
        private Vector3 origin;
        private LineRenderer destinationOutline;

        private void Awake()
        {
            int width = Mathf.Max(1, columns), depth = Mathf.Max(1, rows);
            transform.localScale = new Vector3(width * tileSize, transform.localScale.y, depth * tileSize);
            Physics.SyncTransforms();
            Camera camera = Camera.main;
            if (camera != null && camera.orthographic)
                // 기존 6×5 씬의 구도는 유지하고 더 큰 전장만 같은 비율로 확장한다.
                camera.orthographicSize = Mathf.Max(3.4f, 4.3f / camera.aspect) * tileSize *
                    Mathf.Max(width / 6f, depth / 5f);

            Bounds bounds = GetComponent<BoxCollider>().bounds;
            tiles = new BattleTile[width, depth];

            // 완전한 정사각형만 중앙에 배치하고 남는 가장자리는 이동 대상에서 제외한다.
            origin = new Vector3(bounds.center.x - width * tileSize / 2f, bounds.max.y,
                bounds.center.z - depth * tileSize / 2f);
            for (int x = 0; x < width; x++)
            for (int z = 0; z < depth; z++)
            {
                Vector3 center = origin + new Vector3(x + 0.5f, 0f, z + 0.5f) * tileSize;
                tiles[x, z] = new BattleTile(new Vector2Int(x, z), center);
            }

            foreach (Vector2Int cell in blockedTiles)
                if (Contains(cell.x, cell.y)) tiles[cell.x, cell.y].Walkable = false;

            for (int x = 0; x <= width; x++)
            {
                Vector3 start = origin + Vector3.right * (x * tileSize);
                DrawBoundary(start, start + Vector3.forward * (depth * tileSize));
            }
            for (int z = 0; z <= depth; z++)
            {
                Vector3 start = origin + Vector3.forward * (z * tileSize);
                DrawBoundary(start, start + Vector3.right * (width * tileSize));
            }

            destinationOutline = CreateLine("Destination", Color.yellow, 0.10f, 4);
            destinationOutline.loop = true;
            destinationOutline.enabled = false;
        }

        private bool Contains(int x, int z)
        {
            return x >= 0 && x < tiles.GetLength(0) && z >= 0 && z < tiles.GetLength(1);
        }

        public bool TryGetWalkableTile(Vector3 point, out BattleTile tile)
        {
            return TryGetTile(point, out tile) && tile.Walkable;
        }

        public bool TryGetTile(Vector3 point, out BattleTile tile)
        {
            int x = Mathf.FloorToInt((point.x - origin.x) / tileSize);
            int z = Mathf.FloorToInt((point.z - origin.z) / tileSize);
            tile = Contains(x, z) ? tiles[x, z] : null;
            return tile != null;
        }

        // 실제 위치와 각 부대의 현재 목적지를 조회하므로 명령 변경/전멸/비활성화 시 오래된 예약이 남지 않는다.
        public bool IsAvailable(BattleTile tile, Squad requester)
        {
            foreach (var unit in Squad.Active)
                if (unit != null && unit != requester && !unit.WaitingFor(requester) && unit.ReservesTile(this, tile)) return false;
            return true;
        }

        private LineRenderer CreateLine(string label, Color color, float thickness, int count)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.widthMultiplier = thickness;
            line.positionCount = count;
            line.sharedMaterial = GetComponent<MeshRenderer>().sharedMaterial;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            line.SetPropertyBlock(properties);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private void DrawBoundary(Vector3 start, Vector3 end)
        {
            LineRenderer line = CreateLine("Tile boundary", new Color(0.14f, 0.23f, 0.18f), 0.04f, 2);
            line.SetPosition(0, start + Vector3.up * 0.04f);
            line.SetPosition(1, end + Vector3.up * 0.04f);
        }

        public void ShowDestination(BattleTile tile)
        {
            float half = tileSize * 0.47f;
            Vector3 center = tile.Center + Vector3.up * 0.08f;
            destinationOutline.SetPosition(0, center + new Vector3(-half, 0, -half));
            destinationOutline.SetPosition(1, center + new Vector3(-half, 0, half));
            destinationOutline.SetPosition(2, center + new Vector3(half, 0, half));
            destinationOutline.SetPosition(3, center + new Vector3(half, 0, -half));
            destinationOutline.enabled = true;
        }
    }
}
