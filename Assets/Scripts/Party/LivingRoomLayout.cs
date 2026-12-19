using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HouseParty
{
    [Serializable]
    public sealed class LivingRoomLayout
    {
        [Serializable]
        public sealed class Entry
        {
            public string Id, Title, ParentId, Binding, TexturePath, SpriteName, Anchor, ScenePath;
            public string OnTexturePath, OnSpriteName, AlternateFor;
            public string[] ObjectIds;
            public float Left, Top, Width, Height;
            public int Rotation, Order;
            public bool IsPoint => Binding == "point";
            public Rect Pixels => new Rect(Left, Top, Width, Height);
        }

        [Serializable]
        public sealed class Patch
        {
            public string Name;
            public int SourceX, SourceY, SourceWidth, SourceHeight;
            public int Left, Top, Width, Height, Repeat;
        }

        public int Version, Floor, CanvasWidth, CanvasHeight;
        public string Unit, Origin, BackgroundId;
        public Entry[] Rows;
        public Patch[] Patches;
        public Entry Background => Get(BackgroundId);

        public static LivingRoomLayout Load(int floor = 1)
        {
            string path = floor switch
            {
                1 => "Party/LivingRoomLayout", 2 => "Party/UpstairsLayout",
                _ => throw new ArgumentOutOfRangeException(nameof(floor))
            };
            var asset = Resources.Load<TextAsset>(path);
            if (!asset) throw new FileNotFoundException($"Resources/{path}.json");
            var layout = Parse(asset.text);
            if (layout.Floor != floor) throw new InvalidDataException($"{path}.json의 Floor가 {floor}이 아닙니다.");
            return layout;
        }

        public static LivingRoomLayout Parse(string json)
        {
            var layout = JsonUtility.FromJson<LivingRoomLayout>(json);
            if (layout == null || layout.Version is not (1 or 2) || layout.Floor is not (1 or 2) ||
                (layout.Version == 1 && layout.Floor != 1) || layout.Unit != "px" ||
                layout.Origin != "top-left" || layout.Rows == null || string.IsNullOrWhiteSpace(layout.BackgroundId))
                throw new InvalidDataException("배치 테이블의 버전, 층, 좌표계와 Rows를 확인하세요.");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in layout.Rows)
            {
                if (row == null || string.IsNullOrWhiteSpace(row.Id) || !ids.Add(row.Id) ||
                    !float.IsFinite(row.Left) || !float.IsFinite(row.Top) ||
                    !float.IsFinite(row.Width) || !float.IsFinite(row.Height) || row.ObjectIds == null ||
                    (row.IsPoint ? row.Width != 0 || row.Height != 0 : row.Width <= 0 || row.Height <= 0))
                    throw new InvalidDataException($"잘못된 배치 항목 또는 중복 ID — {row?.Id}");
                if (layout.Version == 2 && row.ObjectIds.Length > 0 &&
                    (string.IsNullOrWhiteSpace(row.Anchor) || Array.Exists(row.ObjectIds, string.IsNullOrWhiteSpace)))
                    throw new InvalidDataException($"{row.Id}의 오브젝트 ID와 위치 기준점을 확인하세요.");
                bool image = row.Binding is "texture" or "sprite" or "inferred";
                if (string.IsNullOrEmpty(row.OnTexturePath) != string.IsNullOrEmpty(row.OnSpriteName) ||
                    (!string.IsNullOrEmpty(row.OnTexturePath) && row.Binding != "texture"))
                    throw new InvalidDataException($"{row.Id}의 점등 스프라이트를 확인하세요.");
                bool known = row.Binding is "texture" or "group" or "backgroundRegion" ||
                    (layout.Version == 2 ? row.Binding is "sprite" or "point" : row.Binding is "inferred" or "unassigned");
                if (!known || image != !string.IsNullOrWhiteSpace(row.TexturePath) ||
                    (layout.Version == 2 && image != !string.IsNullOrWhiteSpace(row.SpriteName)) ||
                    (row.Rotation != 0 && (row.Rotation != 90 || row.Binding != "sprite")))
                    throw new InvalidDataException($"{row.Id}의 Binding, TexturePath, SpriteName과 Rotation을 확인하세요.");
                if (row.Binding != "unassigned" && (string.IsNullOrWhiteSpace(row.ScenePath) ||
                    Array.Exists(row.ScenePath.Split('/'), part => part is "" or "." or "..") || !paths.Add(row.ScenePath)))
                    throw new InvalidDataException($"{row.Id}의 씬 경로가 없거나 중복됩니다.");
            }
            foreach (var patch in layout.Patches ?? Array.Empty<Patch>())
                if (patch == null || patch.SourceX < 0 || patch.SourceY < 0 ||
                    patch.SourceWidth <= 0 || patch.SourceHeight <= 0 || patch.Width <= 0 ||
                    patch.Height <= 0 || patch.Repeat <= 0 || patch.Repeat > layout.Background.Width / patch.Width)
                    throw new InvalidDataException("배경 보정 영역의 좌표, 크기와 반복 횟수를 확인하세요.");
            if (layout.Background.Binding is not ("texture" or "sprite") || layout.Background.Rotation != 0)
                throw new InvalidDataException("배경 이미지가 필요합니다.");
            foreach (var row in layout.Rows)
                if (!string.IsNullOrEmpty(row.ParentId) && (string.IsNullOrEmpty(row.ScenePath) ||
                    !row.ScenePath.StartsWith(layout.Get(row.ParentId).ScenePath + "/", StringComparison.Ordinal)))
                    throw new InvalidDataException($"{row.Id}의 ParentId를 확인하세요.");
            foreach (var row in layout.Rows)
                if (!string.IsNullOrEmpty(row.AlternateFor) &&
                    (row.Id == row.AlternateFor || layout.Get(row.AlternateFor).ParentId != row.ParentId))
                    throw new InvalidDataException($"{row.Id}의 대체 이미지 연결을 확인하세요.");
            return layout;
        }

        public Entry Get(string id) => Array.Find(Rows, row => row.Id == id) ??
            throw new InvalidDataException($"배치 ID를 찾을 수 없습니다. {id}");

        // ParentId groups parts. Every source rectangle is absolute, including fan components.
        // Use the full background renderer bounds and preserve any overhang on all four sides.
        public Rect WorldRect(string id, Bounds backgroundBounds)
        {
            var bg = Background;
            var row = Get(id);
            float sx = backgroundBounds.size.x / bg.Width;
            float sy = backgroundBounds.size.y / bg.Height;
            return new Rect(backgroundBounds.min.x + (row.Left - bg.Left) * sx,
                backgroundBounds.max.y - (row.Top - bg.Top + row.Height) * sy,
                row.Width * sx, row.Height * sy);
        }
    }
}
