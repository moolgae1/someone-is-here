using UnityEngine;

namespace HouseParty
{
    // Cosmetic only. Reconstruct the current shot from simulation time, including after a skip.
    [DisallowMultipleComponent]
    public sealed class BeerPongDisplay : MonoBehaviour
    {
        [SerializeField] PartySimulationManager manager;
        [SerializeField] Transform ball;
        [SerializeField] SpriteRenderer upright, fallen;

        // Rim centers relative to the middle of the supplied upright sprite, in table space.
        static readonly Vector2[] Rims = {
            new(1.77f, .25f), new(2.43f, 0), new(3.09f, -.27f),
            new(3.73f, -.56f), new(3.09f, .25f), new(3.76f, -.03f)
        };
        Vector3 home, fallenOrigin;
        bool moving;
        int tippedSide;

        void LateUpdate()
        {
            var state = manager ? manager.State : null;
            bool first = state != null && state.InMatch(state.First);
            bool second = state != null && state.InMatch(state.SecondPlayer);
            if (state == null || state.Ended || state.Ball != BallState.Table || (!first && !second) ||
                !ball || !upright || !fallen || manager.RoundProgress <= 0)
            {
                Clear();
                return;
            }

            if (!moving)
            {
                home = ball.localPosition;
                fallenOrigin = fallen.transform.localPosition;
                moving = true;
            }
            bool pair = first && second;
            int count = pair ? 8 : 6;
            float progress = manager.RoundProgress * count;
            int shot = Mathf.Min((int)progress, count - 1);
            float t = progress - shot;
            int side = (pair ? shot % 2 == 0 : first) ? 1 : -1;
            var spot = Rims[pair ? shot / 2 : shot];
            Vector3 start = new(-side * 4.35f, 1.14f, 0);
            var rim = upright.transform.localPosition + new Vector3(side * spot.x, spot.y, 0);
            const float impact = .70f;
            float u = Mathf.InverseLerp(.15f, impact, t);
            var pos = Vector3.Lerp(start, rim, u) + Vector3.up * (7.6f * u * (1 - u));
            if (t < .15f && (shot == 0 || !pair)) pos = Vector3.Lerp(home, start, t / .15f);
            if (t >= impact)
            {
                var next = pair && shot + 1 < count ? new Vector3(-start.x, start.y, 0) : home;
                pos = Vector3.Lerp(rim, next, Mathf.InverseLerp(.78f, 1, t));
            }
            ball.localPosition = pos;
            ShowCups(t >= impact && t < 1 ? side : 0);
        }

        void ShowCups(int side)
        {
            if (tippedSide == side) return;
            tippedSide = side;
            upright.enabled = side == 0;
            // The spill adds padding on the left. Mirror its center as well as the image.
            var center = fallenOrigin;
            if (side > 0) center.x = 2 * upright.transform.localPosition.x - center.x;
            fallen.transform.localPosition = center;
            fallen.flipX = side > 0;
            fallen.enabled = side != 0;
        }

        void Clear()
        {
            if (!moving) return;
            if (ball && manager && manager.State?.Ball == BallState.Table) ball.localPosition = home;
            if (upright && fallen) ShowCups(0);
            moving = false;
        }

        void OnDisable() => Clear();
    }
}
