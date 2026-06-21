using System;
using System.Threading;
using Edgar.GraphBasedGenerator.Common.LayoutEvolvers.SimulatedAnnealing;
using Edgar.GraphBasedGenerator.Common.LayoutGenerators;
using Edgar.Common.Interfaces;

namespace Edgar.GraphBasedGenerator.Grid2D
{
    /// <summary>
    /// Common boilerplate for the three pipeline-style generators. Subclasses
    /// build the concrete <see cref="LayoutGenerators.ChainBasedGenerator{TLayout, TOutputLayout, TNode}"/>
    /// pipeline in their constructor, wire its events up to the public events
    /// defined here, and implement <see cref="DoGenerateLayout"/>.
    /// </summary>
    public abstract class GraphBasedGeneratorGrid2DBase<TOutputLayout>
        : IRandomInjectable, ICancellable, IObservableGenerator<TOutputLayout>
    {
        private event Action OnPerturbedInternal;

        public abstract long TimeTotal { get; }

        public abstract int IterationsCount { get; }

        public TOutputLayout GenerateLayout()
        {
            var earlyStoppingHandler = GetEarlyStoppingHandler(DateTime.Now);
            OnPerturbedInternal += earlyStoppingHandler;
            var layout = DoGenerateLayout();
            OnPerturbedInternal -= earlyStoppingHandler;
            return layout;
        }

        public abstract void InjectRandomGenerator(Random random);

        public void SetCancellationToken(CancellationToken? cancellationToken)
        {
            if (IsEarlyStoppingEnabled())
            {
                throw new InvalidOperationException("Cannot use cancellation token when early stopping enabled");
            }

            DoSetCancellationToken(cancellationToken);
        }

        public event Action<TOutputLayout> OnPerturbed;
        public event Action<TOutputLayout> OnPartialValid;
        public event Action<TOutputLayout> OnValid;
        public event EventHandler<SimulatedAnnealingEventArgs> OnSimulatedAnnealingEvent;

        protected void RaiseOnPerturbed(TOutputLayout layout) => OnPerturbed?.Invoke(layout);
        protected void RaiseOnPartialValid(TOutputLayout layout) => OnPartialValid?.Invoke(layout);
        protected void RaiseOnValid(TOutputLayout layout) => OnValid?.Invoke(layout);
        protected void RaiseOnSimulatedAnnealingEvent(object sender, SimulatedAnnealingEventArgs args)
            => OnSimulatedAnnealingEvent?.Invoke(sender, args);

        protected abstract TOutputLayout DoGenerateLayout();

        protected abstract void DoSetCancellationToken(CancellationToken? cancellationToken);

        /// <summary>
        /// Called by subclasses from the simulated-annealing evolver's
        /// <c>OnPerturbed</c> event so that the early-stopping mechanism is
        /// notified on every perturbation.
        /// </summary>
        protected void NotifyPerturbed()
        {
            OnPerturbedInternal?.Invoke();
        }

        protected abstract bool IsEarlyStoppingEnabled();

        protected abstract bool IsIterationsExceeded(int iterations);

        protected abstract bool IsTimeExceeded(int iterations, TimeSpan elapsed);

        private Action GetEarlyStoppingHandler(DateTime generatorStarted)
        {
            var iterations = 0;
            var cts = new CancellationTokenSource();

            if (IsEarlyStoppingEnabled())
            {
                DoSetCancellationToken(cts.Token);
            }

            return () =>
            {
                iterations++;

                if (IsIterationsExceeded(iterations))
                {
                    cts.Cancel();
                }

                if (IsTimeExceeded(iterations, DateTime.Now - generatorStarted))
                {
                    cts.Cancel();
                }
            };
        }
    }
}
