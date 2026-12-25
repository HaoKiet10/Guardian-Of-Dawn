using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Công binh at work (GDD 4.6): in the day, soldiers with nobody to fight leave the row for a hurt, cracked,
    // overheated or ruined structure within the squad's range, and put it right for free. Each goes along the road to the point nearest to it, crosses over, mends,
    // and comes back the same way. Somebody always holds the road: with nobody left there, one drops his job.
    // Added by the Squad when its definition can repair or rebuild.
    [RequireComponent(typeof(Squad))]
    public class RepairCrew : MonoBehaviour
    {
        // Worth a walk below this share of health; two go below the second.
        private const float WorthMending = 0.9f, NeedsTwo = 0.4f;
        // They hurry to a job.
        private const float Haste = 1.25f;
        private const float RoadEdge = 0.3f;

        private enum Stage { AlongRoad, Across, Working, Back }

        private class Job
        {
            public Soldier soldier;
            public Structure structure;
            public BuildPlot plot;
            public Stage stage;
            public int seat;
            public float at;
            public float lane;
            public float turns;
            public bool rebuilding;
            // Cooling it down or closing its cracks: how long so far, and its bar.
            public float fixing;
            public BuildProgressBar bar;
        }

        private readonly List<Job> jobs = new List<Job>();
        private Squad squad;
        private float mendedTowardXp;

        public int WorkerCount => this.jobs.Count;
        // The plot being rebuilt, or null.
        public BuildPlot Rebuilding
        {
            get
            {
                Job job = this.jobs.Find(j => j.rebuilding);
                return job != null ? job.plot : null;
            }
        }

        public bool IsMending(Structure structure) => this.jobs.Exists(j => j.structure == structure && j.stage == Stage.Working);

        // Once each turn of a wrench on a tower, with the tower's position (the repair sound).
        public static event System.Action<Vector2> WrenchTurned;

        private void Awake() => this.squad = GetComponent<Squad>();

        // Everyone drops his job where he is (the squad was sent away, or the day is over).
        public void Recall()
        {
            foreach (Job job in this.jobs) Leave(job);
            this.jobs.Clear();
        }

        private static void HideBar(Job job)
        {
            BuildProgressBar.Hide(job.bar);
            job.bar = null;
        }

        private void OnDisable()
        {
            foreach (Job job in this.jobs) HideBar(job);
        }

        private void Leave(Job job)
        {
            HideBar(job);
            if (job.soldier == null) return;
            if (job.soldier.Animator != null) job.soldier.Animator.StopWork();
            this.squad.TakeBack(job.soldier);
        }

        private void Update()
        {
            for (int i = this.jobs.Count - 1; i >= 0; i--)
            {
                if (this.jobs[i].soldier == null || !this.jobs[i].soldier.IsAlive)
                {
                    HideBar(this.jobs[i]);
                    this.jobs.RemoveAt(i);
                }
            }
            if (this.squad.IsWiped || this.squad.IsMoving || this.squad.Post == null) return;
            if (!this.squad.InDayFight)
            {
                if (this.jobs.Count > 0) Recall();
                return;
            }
            GuardTheRoad();
            Assign();
            for (int i = this.jobs.Count - 1; i >= 0; i--)
            {
                if (!Step(this.jobs[i], Time.deltaTime)) continue;
                Leave(this.jobs[i]);
                this.jobs.RemoveAt(i);
            }
        }

        private bool InReach(Structure structure) =>
            Vector2.Distance(this.squad.transform.position, structure.transform.position) <= this.squad.Definition.RepairRange;

        // The last one on the road fell: whoever is closest to it leaves his job and takes the place.
        private void GuardTheRoad()
        {
            if (this.jobs.Count == 0 || this.squad.PresentCount > 0 || this.jobs.Exists(j => j.stage == Stage.Back)) return;
            Job nearest = null;
            float best = float.PositiveInfinity;
            foreach (Job job in this.jobs)
            {
                float distance = Vector2.Distance(job.soldier.transform.position, this.squad.transform.position);
                if (distance >= best) continue;
                nearest = job;
                best = distance;
            }
            nearest.stage = Stage.Back;
        }

        private void Assign()
        {
            // One leaves, one stays: two are needed in the row.
            while (this.squad.PresentCount >= 2)
            {
                BuildPlot plot = Neediest(out int seat);
                Soldier soldier = plot != null ? Idle(plot.Occupant.transform.position) : null;
                if (soldier == null) return;
                this.squad.Release(soldier);
                var job = new Job { soldier = soldier, structure = plot.Occupant, plot = plot, seat = seat };
                if (this.squad.Road != null)
                {
                    job.at = this.squad.Road.Project(soldier.transform.position, out _);
                    job.lane = this.squad.Road.LaneOf(soldier.transform.position, job.at);
                }
                this.jobs.Add(job);
            }
        }

        private BuildPlot Neediest(out int seat)
        {
            BuildPlot best = null;
            float bestShare = WorthMending;
            seat = 0;
            SquadDefinition definition = this.squad.Definition;
            foreach (BuildPlot plot in this.squad.Run.Plots)
            {
                Structure structure = plot != null ? plot.Occupant : null;
                if (structure == null || !InReach(structure)) continue;
                bool ruin = structure.State == StructureState.Rubble;
                bool fix = NeedsFixing(structure);
                if (ruin || fix ? definition.RebuildSeconds <= 0f || structure.IsBuilding
                                : definition.TowerRepairPerSecond <= 0f || structure.IsBuilding) continue;
                float share = Mathf.Min(StructureHealth.ShareOf(structure), fix ? 0.5f : 1f);
                int crew = this.jobs.FindAll(j => j.structure == structure && j.stage != Stage.Back).Count;
                if (share >= bestShare || crew >= (!ruin && share < NeedsTwo ? 2 : 1)) continue;
                best = plot;
                bestShare = share;
                seat = this.jobs.Exists(j => j.structure == structure && j.seat == 0) ? 1 : 0;
            }
            return best;
        }

        // The soldier closest to `at` with nobody to fight, or null.
        private Soldier Idle(Vector2 at)
        {
            Soldier best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (Soldier soldier in this.squad.Members)
            {
                if (soldier.IsAway || soldier.IsStriking || this.squad.FoeFor(soldier) != null) continue;
                float distance = Vector2.Distance(at, soldier.transform.position);
                if (distance >= bestDistance) continue;
                best = soldier;
                bestDistance = distance;
            }
            return best;
        }

        // Moves one job on by a frame; true once the soldier is back on the road.
        private bool Step(Job job, float delta)
        {
            RoadLine road = this.squad.Road;
            if (job.stage != Stage.Back && !StillNeeded(job)) job.stage = Stage.Back;
            Vector2 before = job.soldier.transform.position;
            float pace = this.squad.Definition.MoveSpeed * Haste * delta;
            Vector2 tower = job.structure != null ? (Vector2)job.structure.transform.position : before;
            float gate = road != null ? road.Project(tower, out _) : 0f;
            float gateLane = road != null ? Mathf.Clamp(road.LaneOf(tower, gate), -RoadEdge, RoadEdge) : 0f;
            bool back = false;

            switch (job.stage)
            {
                case Stage.AlongRoad:
                    if (road == null)
                    {
                        job.stage = Stage.Across;
                        break;
                    }
                    job.at = Mathf.MoveTowards(job.at, gate, pace);
                    job.lane = Mathf.MoveTowards(job.lane, gateLane, pace * 0.7f);
                    job.soldier.transform.position = road.At(job.at, job.lane);
                    if (job.at == gate && job.lane == gateLane) job.stage = Stage.Across;
                    break;
                case Stage.Across:
                    Vector2 spot = Spot(tower, road != null ? road.PointAt(gate) : before, job.seat);
                    job.soldier.transform.position = Vector2.MoveTowards(before, spot, pace);
                    if ((Vector2)job.soldier.transform.position == spot) job.stage = Stage.Working;
                    break;
                case Stage.Working:
                    Mend(job, delta);
                    break;
                case Stage.Back:
                    if (road == null)
                    {
                        back = true;
                        break;
                    }
                    float near = road.Project(before, out _);
                    float lane = Mathf.Clamp(road.LaneOf(before, near), -RoadEdge, RoadEdge);
                    Vector2 edge = road.At(near, lane);
                    job.soldier.transform.position = Vector2.MoveTowards(before, edge, pace);
                    back = Vector2.Distance(job.soldier.transform.position, edge) < 0.01f;
                    break;
            }
            if (job.stage != Stage.Working)
            {
                Vector2 moved = (Vector2)job.soldier.transform.position - before;
                job.soldier.SetVelocity(delta > 0f ? moved / delta : Vector2.zero);
            }
            return back;
        }

        private bool StillNeeded(Job job)
        {
            Structure structure = job.structure;
            if (structure == null || job.plot.Occupant != structure || !InReach(structure)) return false;
            if (job.rebuilding) return true; // Mend ends it
            if (structure.State == StructureState.Rubble)
                return this.squad.Definition.RebuildSeconds > 0f;
            if (NeedsFixing(structure) && this.squad.Definition.RebuildSeconds > 0f) return !structure.IsBuilding;
            return !structure.IsBuilding && this.squad.Definition.TowerRepairPerSecond > 0f && StructureHealth.ShareOf(structure) < 1f;
        }

        // Overheated by a lens, or cracked by a storm bolt: not a matter of health, it takes a while of work.
        private static bool NeedsFixing(Structure structure) => structure.State == StructureState.Overheated || structure.IsCracked;

        // Where he stands to work: beside the structure on the road's side; a second one in front of it.
        private static Vector2 Spot(Vector2 tower, Vector2 gate, int seat)
        {
            float side = gate.x >= tower.x ? 1f : -1f;
            return seat == 0 ? tower + new Vector2(side * 0.78f, -0.06f) : tower + new Vector2(side * 0.3f, -0.5f);
        }

        private void Mend(Job job, float delta)
        {
            SquadDefinition definition = this.squad.Definition;
            Structure structure = job.structure;
            Vector2 tower = structure.transform.position;
            job.soldier.SetVelocity(Vector2.zero);
            SoldierAnimator animator = job.soldier.Animator;
            if (animator != null) animator.Work(tower - (Vector2)job.soldier.transform.position);
            SoldierEffects effects = animator != null && animator.Look != null ? animator.Look.Effects : null;

            job.turns += delta;
            if (job.turns >= 0.87f)
            {
                job.turns = 0f;
                if (effects != null) effects.Mending(tower);
                WrenchTurned?.Invoke(tower);
            }

            if (job.rebuilding)
            {
                if (structure.IsBuilding) return;
                job.rebuilding = false;
                job.stage = Stage.Back;
                if (effects != null) effects.Mended(tower);
                // Destroyed again before it was done: no experience.
                if (structure.State != StructureState.Rubble) this.squad.AddXp(definition.XpPerRebuild);
                return;
            }
            if (structure.State == StructureState.Rubble)
            {
                structure.StartRebuild(definition.RebuildSeconds);
                job.rebuilding = true;
                return;
            }
            if (NeedsFixing(structure) && definition.RebuildSeconds > 0f)
            {
                if (job.bar == null) job.bar = BuildProgressBar.Show(tower + Vector2.up * 1.25f);
                job.fixing += delta;
                job.bar.Set(definition.CoolSeconds <= 0f ? 1f : Mathf.Clamp01(job.fixing / definition.CoolSeconds));
                if (job.fixing < definition.CoolSeconds) return;
                HideBar(job);
                job.fixing = 0f;
                structure.CoolDown();
                structure.MendCracks();
                if (effects != null) effects.Mended(tower);
                this.squad.AddXp(definition.XpPerRebuild);
                return;
            }

            StructureHealth health = StructureHealth.Of(structure);
            float done = health.Heal(definition.TowerRepairAt(this.squad.Rank) * delta);
            if (!health.IsHurt && effects != null && done > 0f) effects.Mended(tower);
            if (definition.WallHpPerXp <= 0f) return;
            this.mendedTowardXp += done;
            int earned = Mathf.FloorToInt(this.mendedTowardXp / definition.WallHpPerXp);
            if (earned <= 0) return;
            this.mendedTowardXp -= earned * definition.WallHpPerXp;
            this.squad.AddXp(earned);
        }
    }
}
