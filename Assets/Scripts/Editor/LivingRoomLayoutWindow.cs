using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HouseParty.Editor
{
    // Reloading is read-only. Explicitly applying the table creates one undoable scene edit.
    public sealed class LivingRoomLayoutWindow : EditorWindow
    {
        LivingRoomLayout layout;
        LivingRoomLayout.Entry selected;
        readonly Dictionary<string, (Texture2D texture, Rect uv)> images = new();
        readonly List<(LivingRoomLayout.Entry row, Transform target, SpriteRenderer view)> targets = new();
        LivingRoomLayout.Entry[] layers;
        static readonly string[] Floors = { "1층", "2층" };
        [SerializeField] int floorIndex;
        Vector2 scroll;
        Rect extent;
        string error;
        SpriteRenderer background;
        readonly Dictionary<string, Texture2D> litImages = new();
        bool lightsOn, tipped;
        Vector2 backgroundPixels;

        [MenuItem("Tools/House Party/층별 배치도")]
        static void Open()
        {
            var window = GetWindow<LivingRoomLayoutWindow>("층별 배치도");
            window.minSize = new Vector2(640, 480);
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += Highlight;
            Reload();
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= Highlight;
            SceneView.RepaintAll();
        }

        void OnProjectChange() => Reload();

        void Reload()
        {
            try
            {
                string current = selected?.Id;
                layout = LivingRoomLayout.Load(floorIndex + 1);
                var objects = PartyActions.Load().Objects;
                images.Clear();
                litImages.Clear();
                targets.Clear();
                background = null;
                extent = layout.CanvasWidth > 0 && layout.CanvasHeight > 0
                    ? new Rect(0, 0, layout.CanvasWidth, layout.CanvasHeight) : layout.Background.Pixels;
                foreach (var row in layout.Rows)
                {
                    foreach (var id in row.ObjectIds)
                    {
                        var obj = objects.FirstOrDefault(o => o.Id == id);
                        if (obj == null || (obj.Floor != 0 && obj.Floor != layout.Floor))
                            throw new InvalidDataException($"{row.Id} — 잘못된 조작 ID {id}");
                        var anchor = id == "O13" && layout.Floor == 2 ? nameof(PartyMap.Stairs_2F) : obj.Anchor;
                        if (layout.Version == 2 && row.Anchor != anchor && row.Anchor != obj.TargetAnchor)
                            throw new InvalidDataException($"{row.Id} — {id}의 조작 위치는 {anchor}입니다.");
                    }
                    if (!string.IsNullOrEmpty(row.Anchor) && typeof(PartyMap).GetField(row.Anchor)?.FieldType != typeof(Transform))
                        throw new InvalidDataException($"{row.Id} — PartyMap에 {row.Anchor} 필드가 없습니다.");
                    var rect = row.Pixels;
                    extent = Rect.MinMaxRect(Mathf.Min(extent.xMin, rect.xMin), Mathf.Min(extent.yMin, rect.yMin),
                        Mathf.Max(extent.xMax, rect.xMax), Mathf.Max(extent.yMax, rect.yMax));
                    if (string.IsNullOrWhiteSpace(row.TexturePath)) continue;
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(row.TexturePath);
                    if (!texture) throw new FileNotFoundException(row.TexturePath);
                    var uv = new Rect(0, 0, 1, 1);
                    if (layout.Version == 2)
                    {
                        var sprite = AssetDatabase.LoadAllAssetsAtPath(row.TexturePath).OfType<Sprite>()
                            .FirstOrDefault(s => s.name == row.SpriteName);
                        if (!sprite) throw new InvalidDataException($"{row.TexturePath}에 {row.SpriteName} 스프라이트가 없습니다.");
                        if (row.Binding == "sprite")
                        {
                            var r = sprite.rect;
                            uv = new Rect(r.x / texture.width, r.y / texture.height, r.width / texture.width, r.height / texture.height);
                        }
                    }
                    images.Add(row.Id, (texture, uv));
                    if (!string.IsNullOrEmpty(row.OnTexturePath))
                    {
                        var on = AssetDatabase.LoadAllAssetsAtPath(row.OnTexturePath).OfType<Sprite>()
                            .FirstOrDefault(s => s.name == row.OnSpriteName);
                        if (!on) throw new InvalidDataException($"{row.Id} 점등 스프라이트가 없습니다.");
                        litImages.Add(row.Id, on.texture);
                    }
                }
                layers = layout.Rows.Where(r => images.ContainsKey(r.Id)).OrderBy(r => r.Order).ToArray();
                if (layout.Patches?.Length > 0)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(layout.Background.TexturePath);
                    importer.GetSourceTextureWidthAndHeight(out int w, out int h);
                    backgroundPixels = new Vector2(w, h);
                }
                selected = layout.Rows.FirstOrDefault(r => r.Id == current) ?? layout.Background;
                var game = UnityEngine.Object.FindAnyObjectByType<PartySimulationManager>();
                if (game) ReadScene(game.Map);
                error = null;
            }
            catch (Exception ex) { error = ex.Message; }
            Repaint();
            SceneView.RepaintAll();
        }

        void ReadScene(PartyMap map)
        {
            var floor = layout.Floor == 1 ? map.Floor1 : map.Floor2;
            if (!floor) throw new MissingReferenceException($"{layout.Floor}층 루트가 연결되지 않았습니다.");
            // Positions are absolute. Apply parents before their children, including props on furniture.
            foreach (var row in layout.Rows.Where(r => r.Binding != "unassigned").OrderBy(r => r.ScenePath.Count(c => c == '/')))
            {
                var target = floor.Find(row.ScenePath);
                if (!target) throw new MissingReferenceException($"{layout.Floor}층에서 찾을 수 없습니다. {row.ScenePath}");
                if (layout.Version == 2 && !string.IsNullOrEmpty(row.Anchor) &&
                    (Transform)typeof(PartyMap).GetField(row.Anchor).GetValue(map) != target)
                    throw new InvalidDataException($"{row.ScenePath}와 PartyMap.{row.Anchor}가 일치하지 않습니다.");
                var view = target.GetComponent<SpriteRenderer>();
                if (!EditorApplication.isPlaying && images.ContainsKey(row.Id) && (!view || !view.sprite ||
                    AssetDatabase.GetAssetPath(view.sprite) != row.TexturePath ||
                    layout.Version == 2 && view.sprite.name != row.SpriteName))
                    throw new InvalidDataException($"스프라이트 연결을 확인하세요. {row.ScenePath} / {row.TexturePath} / {row.SpriteName}");
                if (row == layout.Background) background = view;
                else targets.Add((row, target, view));
            }
        }

        void ApplyToScene()
        {
            // Validate the current scene again before recording a single undoable edit.
            Reload();
            if (!background || error != null) return;
            string label = $"{layout.Floor}층 배치도 적용";
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            foreach (var (row, target, view) in targets)
            {
                Rect area = layout.WorldRect(row.Id, background.bounds);
                var center = area.center;
                var size = area.size;
                var parent = target.parent.lossyScale;
                Undo.RecordObject(target, label);
                if (images.TryGetValue(row.Id, out var image))
                {
                    var sprite = view.sprite;
                    bool cropped = row.Binding == "sprite";
                    var pixels = cropped ? sprite.rect.size : new Vector2(image.texture.width, image.texture.height);
                    var pivot = cropped ? sprite.pivot : sprite.rect.position + sprite.pivot;
                    // The table describes the final world box, after rotation.
                    if (row.Rotation == 90)
                    {
                        size = new Vector2(size.y, size.x);
                        parent = new Vector3(parent.y, parent.x, parent.z);
                    }
                    Vector2 unit = new(size.x / pixels.x, size.y / pixels.y);
                    var offset = Vector2.Scale(pivot - pixels * .5f, unit);
                    center += row.Rotation == 90 ? new Vector2(-offset.y, offset.x) : offset;
                    size = unit * sprite.pixelsPerUnit;
                    target.rotation = Quaternion.Euler(0, 0, row.Rotation);
                    Undo.RecordObject(view, label);
                    view.sortingOrder = row.Order;
                }
                if (row.Binding is not ("group" or "point"))
                    target.localScale = new Vector3(size.x / parent.x, size.y / parent.y, target.localScale.z);
                target.position = new Vector3(center.x, center.y, target.position.z);
            }
            Undo.CollapseUndoOperations(group);
            SceneView.RepaintAll();
        }

        void Highlight(SceneView scene)
        {
            if (error != null || selected == null || !background) return;
            var rect = layout.WorldRect(selected.Id, background.bounds);
            using (new Handles.DrawingScope(new Color(1f, .75f, .2f)))
            {
                Handles.DrawWireCube(rect.center, selected.IsPoint ? Vector2.one * .15f : rect.size);
                Handles.Label(new Vector3(rect.xMin, rect.yMax), selected.Title);
            }
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int next = GUILayout.Toolbar(floorIndex, Floors, EditorStyles.toolbarButton, GUILayout.Width(100));
                if (next != floorIndex)
                {
                    floorIndex = next;
                    selected = null;
                    scroll = Vector2.zero;
                    Reload();
                }
                if (floorIndex == 0)
                {
                    lightsOn = GUILayout.Toggle(lightsOn, "네온 켜기", EditorStyles.toolbarButton);
                    tipped = GUILayout.Toggle(tipped, "컵 쓰러짐", EditorStyles.toolbarButton);
                }
                if (GUILayout.Button("테이블 다시 읽기", EditorStyles.toolbarButton)) Reload();
                using (new EditorGUI.DisabledScope(!background || error != null || EditorApplication.isPlayingOrWillChangePlaymode))
                    if (GUILayout.Button($"{floorIndex + 1}층 씬에 배치 적용", EditorStyles.toolbarButton)) ApplyToScene();
            }
            if (error != null) { EditorGUILayout.HelpBox(error, MessageType.Error); return; }
            var bg = layout.Background;
            float scale = Mathf.Min((position.width - 20) / extent.width, position.height * .47f / extent.height);
            var area = GUILayoutUtility.GetRect(1, extent.height * scale + 8, GUILayout.ExpandWidth(true));
            var origin = new Vector2(area.center.x - extent.center.x * scale, area.y + 4 - extent.yMin * scale);
            Rect ScreenRect(LivingRoomLayout.Entry row) => new Rect(origin + row.Pixels.position * scale, row.Pixels.size * scale);
            if (layout.CanvasWidth > 0 && layout.CanvasHeight > 0)
                EditorGUI.DrawRect(new Rect(origin, new Vector2(layout.CanvasWidth, layout.CanvasHeight) * scale), Color.black);
            foreach (var row in layers)
            {
                if (tipped ? layers.Any(other => other.AlternateFor == row.Id) : !string.IsNullOrEmpty(row.AlternateFor)) continue;
                var areaRect = ScreenRect(row);
                var (texture, uv) = images[row.Id];
                if (lightsOn && litImages.TryGetValue(row.Id, out var lit)) texture = lit;
                var matrix = GUI.matrix;
                if (row.Rotation == 90)
                {
                    GUIUtility.RotateAroundPivot(-90, areaRect.center);
                    var size = new Vector2(areaRect.height, areaRect.width);
                    areaRect = new Rect(areaRect.center - size * .5f, size);
                }
                GUI.DrawTextureWithTexCoords(areaRect, texture, uv);
                GUI.matrix = matrix;
                if (row != bg || layout.Patches == null) continue;
                foreach (var patch in layout.Patches)
                {
                    var patchUv = new Rect(patch.SourceX / backgroundPixels.x,
                        1f - (patch.SourceY + patch.SourceHeight) / backgroundPixels.y,
                        patch.SourceWidth / backgroundPixels.x, patch.SourceHeight / backgroundPixels.y);
                    for (int i = 0; i < patch.Repeat; i++)
                        GUI.DrawTextureWithTexCoords(new Rect(origin.x + (patch.Left + i * patch.Width) * scale,
                            origin.y + patch.Top * scale, patch.Width * scale, patch.Height * scale), texture, patchUv);
                }
            }
            // Runtime props have no texture in the scene. Keep their editable positions visible.
            foreach (var row in layout.Rows)
            {
                if (!row.IsPoint) continue;
                var center = ScreenRect(row).center;
                var marker = new Rect(center - Vector2.one * 5, Vector2.one * 10);
                EditorGUI.DrawRect(marker, Color.black);
                EditorGUI.DrawRect(new Rect(center - Vector2.one * 3, Vector2.one * 6), Color.yellow);
                if (GUI.Button(marker, new GUIContent("", row.Title), GUIStyle.none))
                {
                    selected = row;
                    SceneView.RepaintAll();
                }
            }
            Rect box = ScreenRect(selected);
            if (selected.IsPoint) box = new Rect(box.center - Vector2.one * 7, Vector2.one * 14);
            EditorGUI.DrawRect(box, new Color(1f, .8f, .1f, .12f));
            EditorGUI.DrawRect(new Rect(box.xMin, box.yMin, box.width, 2), Color.yellow);
            EditorGUI.DrawRect(new Rect(box.xMin, box.yMax - 2, box.width, 2), Color.yellow);
            EditorGUI.DrawRect(new Rect(box.xMin, box.yMin, 2, box.height), Color.yellow);
            EditorGUI.DrawRect(new Rect(box.xMax - 2, box.yMin, 2, box.height), Color.yellow);

            string status = selected.Binding switch
            {
                "inferred" => "이미지 추정", "group" => "부품 그룹", "backgroundRegion" => "배경에 포함",
                "point" => "위치 기준점", "sprite" => "스프라이트 영역", "unassigned" => "이미지 미지정", _ => "이미지 연결"
            };
            string ids = string.Join(", ", selected.ObjectIds);
            EditorGUILayout.LabelField($"{selected.Title}   {status}   {selected.Anchor}   {ids}   {selected.TexturePath}   {selected.SpriteName}",
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField($"왼쪽 위 기준 px    배경 {bg.Width:0.##} × {bg.Height:0.##}    {layout.Rows.Length}개 항목    * 배경 경계 초과");
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var row in layout.Rows)
            {
                Rect p = row.Pixels, b = bg.Pixels;
                bool outside = p.xMin < b.xMin || p.xMax > b.xMax || p.yMin < b.yMin || p.yMax > b.yMax;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(selected == row, row.Id + (outside ? " *" : ""), "Button", GUILayout.Width(145))
                        && selected != row)
                    {
                        selected = row;
                        SceneView.RepaintAll();
                        Repaint();
                    }
                    GUILayout.Label(row.Title, GUILayout.Width(140));
                    GUILayout.Label($"X  {row.Left:0.##}", GUILayout.Width(74));
                    GUILayout.Label($"Y  {row.Top:0.##}", GUILayout.Width(74));
                    GUILayout.Label($"W  {row.Width:0.##}", GUILayout.Width(74));
                    GUILayout.Label($"H  {row.Height:0.##}", GUILayout.Width(74));
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
