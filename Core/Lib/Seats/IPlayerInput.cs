using System;

namespace Mustaverse.DEAL.Seats
{
    /// <summary>
    /// The single per-seat input seam: every seat — a local human, a bot, or a remote peer — is
    /// presented to gameplay controllers as an <see cref="IPlayerInput"/>, so controllers never know
    /// who is behind a seat. A controller asks the seat to decide for a typed context and receives the
    /// result through a <paramref name="commit"/> callback — synchronously for bot/remote seats, or
    /// after interaction for a local seat.
    ///
    /// Generalized from a shipping game's phase-specific seam (its <c>RequestGrab</c>/<c>RequestArrange</c>
    /// were typed on a concrete game card) to a context-generic <see cref="RequestDecision{TContext,TResult}"/>,
    /// so DEAL bakes in no game vocabulary. Choices are expressed in whatever <c>TContext</c>/<c>TResult</c>
    /// the game defines (e.g. indices into a supplied list), keeping view/transport types off the seam.
    /// Unity-free.
    /// </summary>
    public interface IPlayerInput
    {
        /// <summary>
        /// Request a decision for <paramref name="context"/>; deliver the chosen <typeparamref name="TResult"/>
        /// via <paramref name="commit"/> (invoked at most once). <typeparamref name="TContext"/> describes
        /// the choice (e.g. the options); <typeparamref name="TResult"/> is the decision (e.g. a chosen
        /// index or an ordering). May commit synchronously (bot/remote) or later (local interaction).
        /// </summary>
        void RequestDecision<TContext, TResult>(TContext context, Action<TResult> commit);
    }
}
