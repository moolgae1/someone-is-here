using UnityEngine;

[RequireComponent(typeof(Camera)), DisallowMultipleComponent]
[DefaultExecutionOrder(-500)]
public sealed class CameraAspectRatio : MonoBehaviour
{
    public const float Width = 960f, Height = 540f;
    Camera view;
    int screenWidth, screenHeight;
    Rect originalRect;

    static Rect Fit(int width, int height)
    {
        float scale = Mathf.Min(width / Width, height / Height);
        var size = new Vector2(Width, Height) * scale;
        return new Rect((new Vector2(width, height) - size) * .5f, size);
    }

    void OnEnable()
    {
        view = GetComponent<Camera>();
        originalRect = view.rect;
        Resize();
    }

    void Update()
    {
        if (screenWidth != Screen.width || screenHeight != Screen.height) Resize();
    }

    void Resize()
    {
        screenWidth = Screen.width;
        screenHeight = Screen.height;
        if (screenWidth <= 0 || screenHeight <= 0) return;
        view.pixelRect = Fit(screenWidth, screenHeight);
        view.aspect = Width / Height;
    }

    void OnDisable()
    {
        if (!view) return;
        view.rect = originalRect;
        view.ResetAspect();
    }

    // IMGUI uses screen coordinates, independently of the camera viewport.
    public static Matrix4x4 GuiMatrix
    {
        get
        {
            Rect area = Fit(Screen.width, Screen.height);
            float scale = area.width / Width;
            return Matrix4x4.TRS(area.position, Quaternion.identity, new Vector3(scale, scale, 1));
        }
    }

    public static Vector2 WorldToHud(Camera camera, Vector3 position)
    {
        Vector3 p = camera.WorldToViewportPoint(position);
        return new Vector2(p.x * Width, p.y * Height);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect area = view.pixelRect;
        GUI.depth = -10000;
        if (area.yMin >= .5f)
        {
            BlackBar(new Rect(0, 0, Screen.width, Screen.height - area.yMax));
            BlackBar(new Rect(0, Screen.height - area.yMin, Screen.width, area.yMin));
        }
        if (area.xMin >= .5f)
        {
            BlackBar(new Rect(0, 0, area.xMin, Screen.height));
            BlackBar(new Rect(area.xMax, 0, Screen.width - area.xMax, Screen.height));
        }
    }

    static void BlackBar(Rect rect) =>
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.black, 0, 0);
}
