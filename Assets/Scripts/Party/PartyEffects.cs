using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    // Independent transparent quads leave the props' materials and animated colours intact.
    sealed class PartyEffects
    {
        readonly Transform owner;
        readonly Mesh quad;
        readonly Material material;
        readonly MaterialPropertyBlock properties = new();
        readonly List<MeshRenderer> layers = new();
        int used;
        float windTime;

        public PartyEffects(Transform owner)
        {
            this.owner = owner;
            material = new Material(Resources.Load<Shader>("Party/Interaction"));
            quad = new Mesh
            {
                name = "Party effect",
                vertices = new Vector3[] { new(-.5f, -.5f), new(-.5f, .5f), new(.5f, .5f), new(.5f, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
        }

        public void BeginFrame() => used = 0;

        public void EndFrame()
        {
            for (int i = used; i < layers.Count; i++) layers[i].enabled = false;
        }

        public void Hide()
        {
            used = 0;
            EndFrame();
        }

        void Draw(Vector3 center, Quaternion rotation, Vector2 size, int order, int sortingLayer)
        {
            if (used == layers.Count)
            {
                var go = new GameObject("Party effect");
                go.transform.SetParent(owner, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                layers.Add(renderer);
            }
            var layer = layers[used++];
            layer.transform.SetPositionAndRotation(center, rotation);
            layer.transform.localScale = new Vector3(size.x, size.y, 1);
            layer.sortingLayerID = sortingLayer;
            layer.sortingOrder = order;
            layer.SetPropertyBlock(properties);
            layer.enabled = true;
        }

        public void Glow(SpriteRenderer source, bool selected, bool stairs)
        {
            if (!source || !source.sprite || (!stairs && !source.enabled)) return;
            var sprite = source.sprite;
            var texture = sprite.texture;
            var rect = sprite.rect;
            var t = source.transform;
            Vector2 size = Vector2.Scale(rect.size / sprite.pixelsPerUnit, t.lossyScale);
            Vector2 offset = (rect.size * .5f - sprite.pivot) / sprite.pixelsPerUnit;
            // The trigger extends into the top HUD. Highlight the painted steps below it.
            if (stairs) offset += new Vector2(-.02f, -.11f);
            if (source.flipX) offset.x *= -1;
            if (source.flipY) offset.y *= -1;
            float radius = selected ? .24f : .17f;
            float intensity = selected ? 1.16f + .10f * Mathf.Sin(3 * Time.time) : .70f;
            properties.Clear();
            properties.SetTexture("_MainTex", texture);
            properties.SetVector("_Region", new Vector4(
                (source.flipX ? rect.xMax : rect.xMin) / texture.width,
                (source.flipY ? rect.yMax : rect.yMin) / texture.height,
                (source.flipX ? -rect.width : rect.width) / texture.width,
                (source.flipY ? -rect.height : rect.height) / texture.height));
            properties.SetVector("_Effect", new Vector4(radius / size.x, radius / size.y,
                stairs ? 1 : 0, intensity));
            Draw(t.TransformPoint(offset), t.rotation, size + Vector2.one * (2 * radius),
                selected ? 3 : 2, source.sortingLayerID);
        }

        public void Wind(Vector2 start, Vector2 end, float deltaTime)
        {
            Vector2 path = end - start;
            float length = path.magnitude;
            if (length < .25f) return;
            windTime = Mathf.Repeat(windTime + deltaTime, 120f);
            properties.Clear();
            properties.SetVector("_Effect", new Vector4(length, windTime, 2, 0));
            Draw((start + end) * .5f, Quaternion.Euler(0, 0, Mathf.Atan2(path.y, path.x) * Mathf.Rad2Deg),
                new Vector2(length, .9f), -1, 0);
        }

        public void Dispose()
        {
            foreach (var layer in layers) if (layer) Object.Destroy(layer.gameObject);
            Object.Destroy(quad);
            Object.Destroy(material);
        }
    }
}
