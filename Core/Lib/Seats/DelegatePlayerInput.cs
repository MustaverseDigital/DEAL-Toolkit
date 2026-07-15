using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Seats
{
    /// <summary>
    /// An <see cref="IPlayerInput"/> whose decisions are supplied as typed handlers — the easy way to
    /// build bot, scripted, or remote-fed seats without writing per-context dispatch boilerplate.
    /// Register a <see cref="Func{TContext,TResult}"/> per context type via <see cref="On{TContext,TResult}"/>;
    /// <see cref="RequestDecision{TContext,TResult}"/> routes to the matching handler and commits its
    /// result synchronously.
    ///
    /// Generalizes a shipping game's deterministic bot seat: a seat is just a set of decision policies.
    /// Keep handlers pure (and seed any randomness from the context, via <c>IRng</c>) for reproducible,
    /// replayable seats.
    /// </summary>
    public sealed class DelegatePlayerInput : IPlayerInput
    {
        // Keyed by context type; value is a Func<TContext,TResult>. A context type maps to one result type.
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        /// <summary>Register (or replace) the decision policy for a context type. Returns this for chaining.</summary>
        public DelegatePlayerInput On<TContext, TResult>(Func<TContext, TResult> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            _handlers[typeof(TContext)] = handler;
            return this;
        }

        /// <summary>Remove the handler for a context type. Returns true if one was removed.</summary>
        public bool Remove<TContext>() => _handlers.Remove(typeof(TContext));

        /// <inheritdoc />
        /// <exception cref="InvalidOperationException">
        /// If no handler is registered for <typeparamref name="TContext"/> → <typeparamref name="TResult"/>.
        /// Use <see cref="TryRequestDecision{TContext,TResult}"/> for a non-throwing variant.
        /// </exception>
        public void RequestDecision<TContext, TResult>(TContext context, Action<TResult> commit)
        {
            if (commit == null) throw new ArgumentNullException(nameof(commit));
            if (!_handlers.TryGetValue(typeof(TContext), out var d) || !(d is Func<TContext, TResult> handler))
            {
                throw new InvalidOperationException(
                    $"DelegatePlayerInput: no decision handler registered for context " +
                    $"'{typeof(TContext).Name}' -> '{typeof(TResult).Name}'.");
            }
            commit(handler(context));
        }

        /// <summary>
        /// Non-throwing variant of <see cref="RequestDecision{TContext,TResult}"/>: commits and returns
        /// <c>true</c> when a handler is registered for the context type, or returns <c>false</c> (without
        /// committing) when none is. Use for seats that legitimately don't answer every context.
        /// </summary>
        public bool TryRequestDecision<TContext, TResult>(TContext context, Action<TResult> commit)
        {
            if (commit == null) throw new ArgumentNullException(nameof(commit));
            if (!_handlers.TryGetValue(typeof(TContext), out var d) || !(d is Func<TContext, TResult> handler))
            {
                return false;
            }
            commit(handler(context));
            return true;
        }
    }
}
