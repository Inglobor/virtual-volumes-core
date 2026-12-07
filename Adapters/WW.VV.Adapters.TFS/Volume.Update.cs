using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WW.Radium.Common.Algorithm.Graph;
using WW.Radium.Common.Configuration;
using WW.Radium.Common.Paths;
using WW.Radium.Core.Kernel.Native;

namespace WW.VV.Adapters.TFS
{
    partial class Volume
    {
        class UpdateGraph : DependentTaskGraph<UpdateContext>
        {
            private void ArmTasks()
            {
                foreach (var node in m_Nodes)
                {
                    if (false == node.HasIncomingDependencies)
                    {
                        node.Content.IsRunnable = true;
                    }
                }
            }

            protected override DependentTaskGraph<UpdateContext> CreateInstance()
            {
                return new UpdateGraph();
            }

            private object m_Lock = new object();

            internal void Evaluate(Volume volume)
            {
                ArmTasks();

                while (true)
                {
                    Task[] tasksToWaitFor = null;

                    lock (m_Lock)
                    {
                        // Check whether evaluation is complete
                        if (false == m_Nodes.Any(node => false == node.Content.IsComplete))
                        {
                            // Evaluation is now complete
                            break;
                        }

                        // Evaluation is not complete, check whether we can spawn task(s)
                        var nodesToExecute = m_Nodes.Where(node => node.Content.IsRunnable && (null == node.Content.Task));

                        // Spawn all tasks we can spawn
                        foreach (var node in nodesToExecute)
                        {
                            node.Content.Task = Task.Run(() => HandleNode(volume, node));
                        }

                        // Determine tasks to wait for. There has to be at least one such task.
                        tasksToWaitFor = m_Nodes.Where(node => (null != node.Content.Task)).Select(node => node.Content.Task).ToArray();
                    }

                    // Wait for completion of any task from the wait set
                    Debug.Assert(tasksToWaitFor.Length > 0);

                    Task.WaitAny(tasksToWaitFor);
                }
            }

            private void HandleNode(Volume volume, Node node)
            {
                volume.HandleLayerSetup(node.Content);

                lock (m_Lock)
                {
                    node.Content.IsComplete = true;
                    node.Content.Task = null;

                    foreach (var dependency in node.OutgoingDependencies)
                    {
                        Debug.Assert(false == dependency.Dependent.Content.IsComplete);
                        Debug.Assert(null == dependency.Dependent.Content.Task);
                        Debug.Assert(false == dependency.Dependent.Content.IsRunnable);

                        if (dependency.Dependent.IncomingDependencies.All(dep => dep.Dependee.Content.IsComplete))
                        {
                            dependency.Dependent.Content.IsRunnable = true;
                        }
                    }
                }

            }
        }

        private void HandleLayerSetup(UpdateContext content)
        {
            switch (content.Mode)
            {
                case UpdateMode.Create:
                    {
                        var target = CreateLayer(content.NewConfiguration);

                        lock (m_LayoutLock)
                        {
                            m_Root.Insert(ObjectPathEntry.FromString(content.NewConfiguration.Path), target);
                            m_Layers.Add(target);
                        }
                    }

                    break;

                case UpdateMode.Update:
                    {
                        Layers.LayerBase target = null;

                        lock (m_LayoutLock)
                        {
                            target = m_Layers.Single(layer => layer.BaseConfiguration.ID == content.OriginalConfiguration.ID);
                        }

                        if (false == target.NeedsUpdate(content.NewConfiguration))
                        {
                            return;
                        }

                        if (target.CanUpdate(content.NewConfiguration))     // Determine whether paths match etc.
                        {
                            target.Update(content.NewConfiguration);
                        }
                        else
                        {
                            lock (m_LayoutLock)
                            {
                                m_Layers.Remove(target);
                                target.SDO.Remove(target);
                                m_Root.RemoveEmptySDOs();
                            }

                            target.Dispose();
                            target = CreateLayer(content.NewConfiguration);

                            lock (m_LayoutLock)
                            {
                                m_Root.Insert(ObjectPathEntry.FromString(content.NewConfiguration.Path), target);
                                m_Layers.Add(target);
                            }
                        }
                    }

                    break;

                case UpdateMode.Destroy:
                    {
                        Layers.LayerBase target = null;

                        lock (m_LayoutLock)
                        {
                            target = m_Layers.Single(layer => layer.BaseConfiguration.ID == content.OriginalConfiguration.ID);
                            m_Layers.Remove(target);
                            target.SDO.Remove(target);
                            m_Root.RemoveEmptySDOs();
                        }

                        target.Dispose();
                    }

                    break;

                default:
                    throw new InvalidOperationException($"Unexpected layer setup operation '{content.Mode}'");
            }
        }

        private Layers.LayerBase CreateLayer(LayerBase configuration)
        {
            Layers.LayerBase layer = null;

            try
            {
                if (configuration is MirrorLayer mirrorLayerConfiguration)
                {
                    Layers.Mirror.Layer typedLayer = new Layers.Mirror.Layer(this, configuration);

                    layer = typedLayer;
                    typedLayer.Initialize();
                }
                else
                {
                    throw new NotSupportedException($"'{configuration}' not supported as a layer type");
                }
            }
            catch
            {
                layer?.Dispose();

                throw;
            }

            return layer;
        }

        /// <summary>
        /// Updates volume layer layout.
        /// </summary>
        /// <param name="layers">Ordered set of layers the volume is to contain, from top to bottom layer.</param>
        internal void UpdateLayout(List<Common.Configuration.LayerBase> layers)
        {
            // There are several angles:
            // - Layer resolves can be concurrent
            // - Read only layers can be processed concurrently to other read only layers
            // - RW layers have to be processed after read only/RW layers below them in order and with mapped space overlap
            // - both old and new cfg induce per-layer tasks where old and new task for the same layer can be merged into "update possible"
            //   task as long as dependencies between layers allow that

            // TODO: Creation & deletion vs. update??

            lock (m_StatusLock)
            {
                UpdateGraph currentLayerGraph = null, newLayerGraph = null;

                //lock (m_ConfigurationLock)
                {
                    currentLayerGraph = ConstructDependenciesForLayerSet(m_Layers.Select(layer => layer.BaseConfiguration).ToList(), (uc, l) => uc.OriginalConfiguration = l, UpdateMode.Destroy);
                }

                newLayerGraph = ConstructDependenciesForLayerSet(layers, (uc, l) => uc.NewConfiguration = l, UpdateMode.Create);

                // Merge both graphs into one & add dependency between layers being updated
                UpdateGraph fullGraph = currentLayerGraph.Clone() as UpdateGraph;
                List<DependentTaskGraph<UpdateContext>.Node> baseNodes = fullGraph.Nodes;

                fullGraph.Join(newLayerGraph);

                var newNodes = fullGraph.Nodes.Except(baseNodes).ToDictionary(node => node.ID);
                List<DependentTaskGraph<UpdateContext>.Dependency> updateTargets = new List<DependentTaskGraph<UpdateContext>.Dependency>();

                foreach (var node in baseNodes)
                {
                    if (newNodes.TryGetValue(node.ID, out var newNode))
                    {
                        var dependency = newNode.AddDependency(node);

                        updateTargets.Add(dependency);
                    }
                }

                // Now, for every pair in 'updateTargets' determine whether they can be merged (= no other route between them)
                foreach (var dependency in updateTargets)
                {
                    // Check if nodes can be merged
                    fullGraph.TryMergeDependentNodes(dependency, (original, updated) => new UpdateContext() { Mode = UpdateMode.Update, OriginalConfiguration = original.OriginalConfiguration, NewConfiguration = updated.NewConfiguration });
                }

                // Generate dependent tasks per dependencies in graph
                fullGraph.Evaluate(this);

                // TODO: Note we do not handle layer order at the moment => defaults to graph-driven.
            }
        }

        private UpdateGraph ConstructDependenciesForLayerSet(IList<Common.Configuration.LayerBase> layerSet, Action<UpdateContext, LayerBase> contextSetter, UpdateMode updateMode)
        {
            UpdateGraph graph = new UpdateGraph();

            if ((null == layerSet) || (false == layerSet.Any()))
            {
                return graph;
            }

            List<DependentTaskGraph<UpdateContext>.Node> nodeIndex = new List<DependentTaskGraph<UpdateContext>.Node>();

            // Construct graph nodes
            for (int index = layerSet.Count - 1; index >= 0; --index)
            {
                Common.Configuration.LayerBase layer = layerSet[index];

                var node = new DependentTaskGraph<UpdateContext>.Node()
                {
                    Content = new UpdateContext()
                    {
                        Mode = updateMode,
                        Ordinal = (uint) index
                    },
                    ID = layer.ID
                };

                contextSetter(node.Content, layer);

                graph.AddNode(node);
                nodeIndex.Add(node);
            }

            // Define inter-node dependencies, bottom first
            for (int index = layerSet.Count - 1; index >= 0; --index)
            {
                // A layer is depended on by nearest overlapping different-type predessor and its concurrents
                Common.Configuration.LayerBase pivotLayer = layerSet[index];
                var pivotLayerNode = nodeIndex[index];

                IoMode? collidingIoMode = null;
                bool concurrencyPossible = (pivotLayer.IoMode == IoMode.Read);

                for (int laterLayerIndex = index - 1; laterLayerIndex >= 0; --laterLayerIndex)
                {
                    Common.Configuration.LayerBase laterLayer = layerSet[laterLayerIndex];

                    // Check if overlapping
                    if ((false == LogicalPath.IsPrefix(pivotLayer.Path, laterLayer.Path)) && (false == LogicalPath.IsPrefix(laterLayer.Path, pivotLayer.Path)))
                    {
                        continue;
                    }

                    // Overlapping, check if layer can be processed concurrently
                    if (concurrencyPossible)
                    {
                        if (laterLayer.IoMode == IoMode.Read)
                        {
                            // This layer can initialize concurrently, does not depend on 'layer'
                            continue;
                        }
                        else
                        {
                            // This layer cannot execute concurrently
                            concurrencyPossible = false;
                            collidingIoMode = laterLayer.IoMode;
                        }
                    }
                    else
                    {
                        if (false == collidingIoMode.HasValue)
                        {
                            // This is the first colliding layer
                            collidingIoMode = laterLayer.IoMode;
                        }
                        else if (laterLayer.IoMode != collidingIoMode)
                        {
                            // We already have one colliding layer and this one's IO mode is not compatible
                            break;
                        }
                    }

                    // Current layer depends on base one
                    nodeIndex[laterLayerIndex].AddDependency(pivotLayerNode);

                    if (collidingIoMode != IoMode.Read)
                    {
                        break;
                    }
                }
            }

            // We have all dependencies within layer set established.
            return graph;
        }

        [Flags]
        enum UpdateMode
        {
            Destroy = 1,
            Create = 2,
            Update = Destroy | Create
        }
        class UpdateContext
        {
            public UpdateMode Mode { get; set; }

            public Common.Configuration.LayerBase OriginalConfiguration { get; set; }
            public Common.Configuration.LayerBase NewConfiguration { get; set; }

            public uint Ordinal { get; set; }

            /// <summary>
            /// It's possible to start the task for this node.
            /// </summary>
            public bool IsRunnable { get; internal set; }

            /// <summary>
            /// Task for this node completed already.
            /// </summary>
            public bool IsComplete { get; internal set; }
            public Task Task { get; internal set; }
        }
    }
}
