using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed class CleanupGrid
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.left, Vector2Int.right, Vector2Int.down
        };

        internal static IReadOnlyList<Vector2Int> NeighborOffsets => Directions;

        private readonly Dictionary<Vector2Int, Debris> debris = new();
        private readonly HashSet<Vector2Int> walls = new();
        private readonly int width;
        private readonly int height;

        public CleanupGrid(int width, int height)
        {
            this.width = width;
            this.height = height;
        }

        public int Remaining => debris.Count;
        public IEnumerable<KeyValuePair<Vector2Int, Debris>> DebrisCells => debris;

        public int Width => width;
        public int Height => height;

        public void Add(Vector2Int cell, CleanupBalance.DebrisKind kind, double health, double reward) =>
            debris.Add(cell, new Debris(kind, health, reward));
        public void Block(Vector2Int cell) => walls.Add(cell);
        public bool ContainsDebris(Vector2Int cell) => debris.ContainsKey(cell);
        /// <summary>빔이 지나갈 수 있는 칸(격자 안, 벽 아님).</summary>
        public bool IsOpen(Vector2Int cell) => InBounds(cell) && !walls.Contains(cell);
        public double HealthAt(Vector2Int cell) => debris[cell].Health;
        public void RemoveRestoredDebris(Vector2Int cell) => debris.Remove(cell);

        public void ResetDamage()
        {
            foreach (Debris target in debris.Values)
                target.ResetHealth();
        }

        public bool TryHit(Vector2Int cell, double damage, out double reward, out CleanupBalance.DebrisKind kind)
        {
            reward = 0;
            kind = default;
            if (damage <= 0 || !debris.TryGetValue(cell, out Debris target) || !target.TakeDamage(damage))
                return false;

            debris.Remove(cell);
            reward = target.Reward;
            kind = target.Kind;
            return true;
        }

        public bool TryFindTarget(Vector2Int origin, Queue<Vector2Int> path, out Vector2Int target)
        {
            path.Clear();
            target = default;
            var frontier = new Queue<Vector2Int>();
            var parent = new Dictionary<Vector2Int, Vector2Int> { [origin] = origin };
            var reversePath = new Stack<Vector2Int>();
            frontier.Enqueue(origin);

            while (frontier.Count > 0)
            {
                int layerSize = frontier.Count;
                Vector2Int? attackCell = null;
                for (int i = 0; i < layerSize; i++)
                {
                    Vector2Int current = frontier.Dequeue();
                    foreach (Vector2Int direction in Directions)
                    {
                        Vector2Int next = current + direction;
                        if (debris.ContainsKey(next))
                        {
                            if (attackCell == null || ComesBefore(next, target))
                            {
                                attackCell = current;
                                target = next;
                            }
                        }
                        else if (InBounds(next) && !walls.Contains(next) && parent.TryAdd(next, current))
                        {
                            frontier.Enqueue(next);
                        }
                    }
                }

                if (attackCell is not Vector2Int destination)
                    continue;

                for (Vector2Int cell = destination; cell != origin; cell = parent[cell])
                    reversePath.Push(cell);
                while (reversePath.Count > 0)
                    path.Enqueue(reversePath.Pop());
                return true;
            }

            return false;
        }

        private bool InBounds(Vector2Int cell) =>
            cell.x >= 0 && cell.x < width && cell.y >= 0 && cell.y < height;

        private static bool ComesBefore(Vector2Int first, Vector2Int second) =>
            first.y < second.y || (first.y == second.y && first.x < second.x);

        internal sealed class Debris
        {
            public Debris(CleanupBalance.DebrisKind kind, double health, double reward)
            {
                Kind = kind;
                MaxHealth = health;
                Health = health;
                Reward = reward;
            }

            public CleanupBalance.DebrisKind Kind { get; }
            public double MaxHealth { get; }
            public double Health { get; private set; }
            public double Reward { get; }
            public void ResetHealth() => Health = MaxHealth;

            public bool TakeDamage(double damage)
            {
                Health -= damage;
                return Health <= 0;
            }
        }
    }
}
