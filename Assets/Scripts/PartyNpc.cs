using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    [DisallowMultipleComponent]
    public sealed class PartyNpc : MonoBehaviour
    {
        public Guest identity;
        [SerializeField] string actionId, actionName;
        [SerializeField] int floor = 1;
        public string ActionId => actionId;
        public string RootId => Action?.Parent ?? ActionId;
        public int Floor => floor;
        public bool Moving => path.Count != 0;
        public Vector2 Target { get; private set; }
        public Vector2 Position => transform.position;
        public int Until { get; internal set; }
        public string LastLine { get; internal set; }
        internal PartyAction Action { get; private set; }
        internal bool Returning, ViaSofa;
        internal bool Performing => Action != null && !Moving && Until > 0;

        readonly Queue<(Vector2 point, int floor)> path = new();

        internal void ResetActor()
        {
            path.Clear();
            floor = 1;
            Target = Position;
            LastLine = null;
            ClearAction();
        }

        internal void ClearAction()
        {
            Action = null;
            actionId = actionName = "";
            Until = 0;
            Returning = ViaSofa = false;
        }

        internal void Select(PartyAction row)
        {
            Action = row;
            actionId = row.Id;
            actionName = row.Title;
            Until = 0;
        }

        internal void Waypoint(Vector2 point, int level)
        {
            if (path.Count == 0 && level == floor && (point - Position).sqrMagnitude < 0.000001f) return;
            path.Enqueue((point, level));
            Target = point;
        }

        internal void Walk(float distance)
        {
            while (path.Count > 0)
            {
                var step = path.Peek();
                // Only a paired stair waypoint can change the floor. No walk across the map gap.
                Vector2 old = Position;
                Vector2 next = step.floor == floor ? Vector2.MoveTowards(old, step.point, distance) : step.point;
                if (step.floor == floor) distance = Mathf.Max(0, distance - Vector2.Distance(old, next));
                floor = step.floor;
                transform.position = new Vector3(next.x, next.y, transform.position.z);
                if (next != step.point) break;
                path.Dequeue();
            }
        }
    }
}
