using System;
using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Pathfind;
using Game.SceneFlow;
using Game.Simulation;
using Game.Tools;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;
using Debug = UnityEngine.Debug;

namespace LeftTurnBalancer
{
    public sealed partial class LaneBalancerSystem : GameSystemBase
    {
        private const int VehicleGroups = 16;
        private const int SweepInterval = 128;
        private const int LookAhead = 32;
        private EntityQuery vehicles;
        private SimulationSystem simulation;
        private readonly Dictionary<Entity, TurnDemand> demand = new Dictionary<Entity, TurnDemand>();
        private readonly Dictionary<Entity, TurnPair> pairs = new Dictionary<Entity, TurnPair>();
        private readonly List<Entity> stale = new List<Entity>();
        private uint revision;
        private int assigned;

        protected override void OnCreate()
        {
            base.OnCreate();
            simulation = World.GetOrCreateSystemManaged<SimulationSystem>();
            vehicles = GetEntityQuery(new EntityQueryDesc {
                All = new[] { ComponentType.ReadOnly<Car>(), ComponentType.ReadWrite<CarCurrentLane>(),
                    ComponentType.ReadOnly<UpdateFrame>(), ComponentType.ReadOnly<PathOwner>(),
                    ComponentType.ReadWrite<PathElement>(), ComponentType.ReadWrite<CarNavigationLane>() },
                Any = new[] { ComponentType.ReadOnly<PersonalCar>(), ComponentType.ReadOnly<DeliveryTruck>() },
                None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Ambulance>(), ComponentType.ReadOnly<PoliceCar>(),
                    ComponentType.ReadOnly<FireEngine>(), ComponentType.ReadOnly<PublicTransport>() }
            });
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            demand.Clear();
            pairs.Clear();
            revision = Mod.BalanceRevision;
            assigned = 0;
        }

        internal static bool ChooseDedicated(int recentCrossingDifference, int pendingDifference,
            int nativeApproachDifference, int queuedThroughDedicated, int queuedThroughMixed)
        {
            int queueDifference = Math.Max(-2, Math.Min(2, queuedThroughDedicated - queuedThroughMixed));
            return recentCrossingDifference + pendingDifference + nativeApproachDifference + queueDifference <= 2;
        }

        protected override void OnUpdate()
        {
            if (revision != Mod.BalanceRevision || !Mod.BalancingEnabled)
            {
                demand.Clear();
                revision = Mod.BalanceRevision;
            }
            if (!Mod.BalancingEnabled || !GameManager.instance.gameMode.IsGame()) return;
            uint frame = simulation.frameIndex;
            // Inspect each vehicle once per sweep, on the frame when vanilla will
            // immediately re-evaluate that same group's navigation and reservations.
            bool visitVehicles = frame % SweepInterval < VehicleGroups;
            bool sampleTurns = (frame & 7) == 0 && demand.Count != 0;
            if (!visitVehicles && !sampleTurns) return;

            var topology = new LaneTopology(this);
            CompleteDependency();
            pairs.Clear();
            if (sampleTurns) SampleActiveTurns(topology, frame);
            if (!visitVehicles) return;
            vehicles.SetSharedComponentFilter(new UpdateFrame(frame % VehicleGroups));
            var owners = GetComponentTypeHandle<PathOwner>(true);
            var cars = GetComponentTypeHandle<Car>(true);
            var paths = GetBufferTypeHandle<PathElement>(true);
            var navigation = GetBufferTypeHandle<CarNavigationLane>(true);
            var writablePaths = GetBufferLookup<PathElement>(false);
            var writableNav = GetBufferLookup<CarNavigationLane>(false);
            var currentLanes = GetComponentLookup<CarCurrentLane>(false);
            var entities = GetEntityTypeHandle();

            using (var chunks = vehicles.ToArchetypeChunkArray(Allocator.Temp))
            {
                foreach (var chunk in chunks)
                {
                    var ownerData = chunk.GetNativeArray(ref owners);
                    var carData = chunk.GetNativeArray(ref cars);
                    var pathBuffers = chunk.GetBufferAccessor(ref paths);
                    var navBuffers = chunk.GetBufferAccessor(ref navigation);
                    var ids = chunk.GetNativeArray(entities);
                    for (int i = 0; i < chunk.Count; i++)
                    {
                        if ((carData[i].m_Flags & CarFlags.Emergency) != 0) continue;
                        if (!Stable(ownerData[i])) continue;
                        ConsiderNavigation(topology, ids[i], navBuffers[i], writableNav, currentLanes, frame);
                        ConsiderPath(topology, ids[i], ownerData[i], pathBuffers[i], writablePaths, frame);
                    }
                }
            }
        }

        private void SampleActiveTurns(in LaneTopology topology, uint frame)
        {
            stale.Clear();
            foreach (var entry in demand)
            {
                var state = entry.Value;
                // Inactive intersections stop consuming simulation time and
                // memory. Entity versions protect against lane-index reuse.
                if (unchecked(frame - state.LastAssignment) > 16384 ||
                    !topology.HasPair(entry.Key, state.Pair))
                {
                    stale.Add(entry.Key);
                    continue;
                }
                Sample(topology, state, frame);
                if (unchecked(frame - state.LastValidation) >= 128)
                    state.Validate(topology, frame);
            }
            foreach (var master in stale) demand.Remove(master);
        }

        private static void Sample(in LaneTopology topology, TurnDemand state, uint frame)
        {
            state.AdvanceTime(frame);
            state.BeginSample();
            topology.ObserveEntries(state, state.Pair.Dedicated, true);
            topology.ObserveEntries(state, state.Pair.Mixed, false);
            state.EndSample();
        }

        private static bool Stable(PathOwner owner)
        {
            const PathFlags changing = PathFlags.Pending | PathFlags.Failed | PathFlags.Obsolete | PathFlags.Updated |
                PathFlags.Scheduled | PathFlags.Append | PathFlags.Stuck | PathFlags.Divert |
                PathFlags.DivertObsolete | PathFlags.CachedObsolete;
            return (owner.m_State & changing) == 0;
        }

        private TurnPair GetPair(in LaneTopology topology, Entity master)
        {
            if (!pairs.TryGetValue(master, out var pair))
            {
                pair = topology.ResolvePair(master);
                pairs.Add(master, pair);
            }
            return pair;
        }

        private TurnDemand GetDemand(in LaneTopology topology, Entity master, TurnPair pair,
            Entity dedicatedIn, Entity mixedIn, uint frame)
        {
            if (!demand.TryGetValue(master, out var state) || state.Pair.Dedicated != pair.Dedicated ||
                state.Pair.Mixed != pair.Mixed)
            {
                state = new TurnDemand(pair, frame);
                demand[master] = state;
                Sample(topology, state, frame);
            }
            if (state.ApproachFrame != frame)
            {
                state.ApproachFrame = frame;
                state.ApproachVehicles.Clear();
                state.NativeDifference = 0;
                state.QueuedDedicated = topology.ObserveApproach(state, dedicatedIn);
                state.QueuedMixed = topology.ObserveApproach(state, mixedIn);
            }
            return state;
        }

        private static bool PreferDedicated(TurnDemand state) => ChooseDedicated(state.RecentDifference,
            state.PendingDifference, state.NativeDifference, state.QueuedDedicated, state.QueuedMixed);

        private void Record(Entity master, Entity connector, bool dedicated)
        {
            if (++assigned == 1 || assigned % 4096 == 0)
                Debug.Log($"[LeftTurnBalancer] Planned {assigned} eligible left turns; latest master={master} connector={connector} dedicated={dedicated}");
        }

        private void ConsiderNavigation(in LaneTopology topology, Entity vehicle, DynamicBuffer<CarNavigationLane> nav,
            BufferLookup<CarNavigationLane> writableNav, ComponentLookup<CarCurrentLane> currentLanes, uint frame)
        {
            for (int i = 2; i + 2 < nav.Length; i++)
            {
                var turn = nav[i];
                if ((turn.m_Flags & CarLaneFlags.TurnLeft) == 0 || !LaneTopology.FlexibleNavigation(turn)) continue;
                Entity master = topology.MasterOf(turn.m_Lane);
                if (master == Entity.Null || !topology.IsMasterTurn(master)) continue;
                var pair = GetPair(topology, master);
                if (pair.Mixed != turn.m_Lane ||
                    !topology.TryNavigationApproaches(pair, nav, i, out var dedicatedIn, out var mixedIn)) continue;
                var state = GetDemand(topology, master, pair, dedicatedIn, mixedIn, frame);
                if (state.IsPending(vehicle) || !PreferDedicated(state)) continue;
                var current = currentLanes[vehicle];
                if (current.m_Lane == Entity.Null || (current.m_LaneFlags & (CarLaneFlags.Obsolete |
                    CarLaneFlags.IsBlocked | CarLaneFlags.EndReached | CarLaneFlags.EndOfPath)) != 0) return;
                // A concrete target entering vanilla's lookahead gets FixedLane.
                // Apply that same hint to the future turn and ask vanilla to plan
                // its legal lane changes. Leave the neighbouring rows and cursor alone.
                turn.m_Lane = pair.Dedicated;
                turn.m_Flags |= CarLaneFlags.FixedLane;
                var selected = writableNav[vehicle];
                selected[i] = turn;
                current.m_LaneFlags |= CarLaneFlags.UpdateOptimalLane;
                currentLanes[vehicle] = current;
                state.Commit(vehicle, -1, true, frame);
                Record(master, turn.m_Lane, true);
                return;
            }
        }

        private void ConsiderPath(in LaneTopology topology, Entity vehicle, PathOwner owner,
            DynamicBuffer<PathElement> path, BufferLookup<PathElement> writablePaths, uint frame)
        {
            if (owner.m_ElementIndex < 0 || owner.m_ElementIndex >= path.Length) return;
            int end = Math.Min(path.Length - 2, owner.m_ElementIndex + LookAhead);
            for (int i = owner.m_ElementIndex + 2; i < end; i++)
            {
                var element = path[i];
                if (!LaneTopology.FullForward(element) || !topology.IsMasterTurn(element.m_Target)) continue;
                var pair = GetPair(topology, element.m_Target);
                if (pair.Dedicated == Entity.Null ||
                    !topology.TryApproaches(pair, path, i, out var dedicatedIn, out var mixedIn)) continue;
                var master = element.m_Target;
                var state = GetDemand(topology, master, pair, dedicatedIn, mixedIn, frame);
                if (state.IsPending(vehicle)) continue;
                bool dedicated = PreferDedicated(state);
                element.m_Target = dedicated ? pair.Dedicated : pair.Mixed;
                // Mark only a buffer that receives an assignment as changed.
                var selectedPath = writablePaths[vehicle];
                selectedPath[i] = element;
                state.Commit(vehicle, i, dedicated, frame);
                Record(master, element.m_Target, dedicated);
                return;
            }
        }
    }

    internal sealed class TurnDemand
    {
        internal readonly TurnPair Pair;
        internal uint LastAssignment, LastValidation, ApproachFrame;
        internal int RecentDifference, PendingDifference, NativeDifference, QueuedDedicated, QueuedMixed;
        private struct Commitment
        {
            internal int Index;
            internal bool Dedicated;
            internal uint Frame;
        }
        private readonly Dictionary<Entity, Commitment> pending = new Dictionary<Entity, Commitment>();
        private readonly List<Entity> expired = new List<Entity>();
        private struct Entry
        {
            internal int Side;
            internal uint Frame;
        }
        private readonly Queue<Entry> recent = new Queue<Entry>(32);
        private uint sampleFrame;
        internal readonly HashSet<Entity> ApproachVehicles = new HashSet<Entity>();
        private HashSet<Entity> previous = new HashSet<Entity>(), current = new HashSet<Entity>();

        internal TurnDemand(TurnPair pair, uint frame)
        {
            Pair = pair;
            LastAssignment = LastValidation = frame;
            ApproachFrame = unchecked(frame - 1);
        }

        internal bool IsPending(Entity vehicle) => pending.ContainsKey(vehicle);
        internal void AdvanceTime(uint frame)
        {
            sampleFrame = frame;
            while (recent.Count != 0 && unchecked(frame - recent.Peek().Frame) > 8192)
                RecentDifference -= recent.Dequeue().Side;
        }
        internal void BeginSample() => current.Clear();
        internal void EndSample()
        {
            var swap = previous;
            previous = current;
            current = swap;
        }

        internal void Observe(Entity vehicle, bool dedicated)
        {
            if (!current.Add(vehicle) || previous.Contains(vehicle)) return;
            // On physical entry the real lane replaces the prediction. It may
            // differ if vanilla invalidated a path after a network edit.
            Cancel(vehicle);
            int side = dedicated ? 1 : -1;
            if (recent.Count == 32) RecentDifference -= recent.Dequeue().Side;
            recent.Enqueue(new Entry { Side = side, Frame = sampleFrame });
            RecentDifference += side;
        }

        internal void Commit(Entity vehicle, int pathIndex, bool dedicated, uint frame)
        {
            if (pending.ContainsKey(vehicle)) return;
            pending.Add(vehicle, new Commitment { Index = pathIndex, Dedicated = dedicated, Frame = frame });
            PendingDifference += dedicated ? 1 : -1;
            LastAssignment = frame;
        }

        private void Cancel(Entity vehicle)
        {
            if (!pending.TryGetValue(vehicle, out var old)) return;
            PendingDifference -= old.Dedicated ? 1 : -1;
            pending.Remove(vehicle);
        }

        internal void Validate(in LaneTopology topology, uint frame)
        {
            expired.Clear();
            foreach (var entry in pending)
            {
                var p = entry.Value;
                if (unchecked(frame - p.Frame) > 16384 || !topology.StillPlanned(entry.Key,
                    p.Index, p.Dedicated ? Pair.Dedicated : Pair.Mixed)) expired.Add(entry.Key);
            }
            foreach (var vehicle in expired) Cancel(vehicle);
            LastValidation = frame;
        }
    }
}
