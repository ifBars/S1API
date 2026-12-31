using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using S1API.Internal.Lifecycle;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace S1API.Internal.Abstraction
{
    /// <summary>
    /// Provides the internal implementation for cross-runtime Unity event subscriptions.
    /// </summary>
    [Obsolete("Use S1API.Utils.EventHelper instead. This compatibility type will be hidden from public usage in a future update.")]
    public static class EventHelper
    {
        // The values hold the exact delegate Unity got. On IL2CPP every conversion from Action makes a new native
        // delegate, and Unity only removes the one that was added.
        private static readonly Dictionary<Action, object> SubscribedActions =
            new Dictionary<Action, object>();

        private static readonly Dictionary<Delegate, object> SubscribedGenericActions =
            new Dictionary<Delegate, object>();

        internal static void AddListener(Action listener, Action<Action> subscribe, UnityEngine.Object? owner = null)
        {
            if (SubscribedActions.ContainsKey(listener))
                return;

            Action relay = SceneReferences.Relay(listener, owner);
            subscribe(relay);
            SubscribedActions.Add(listener, relay);
            ForgetOnUnload(SubscribedActions, listener, relay, owner);
        }

        internal static void RemoveListener(Action listener, Action<Action> unsubscribe)
        {
            if (!SubscribedActions.TryGetValue(listener, out object? relay))
                return;

            unsubscribe((Action)relay);
            SubscribedActions.Remove(listener);
        }

        /// <summary>
        /// Adds a listener to a Unity event in a Mono and IL2CPP compatible manner.
        /// </summary>
        /// <param name="listener">The callback to subscribe.</param>
        /// <param name="unityEvent">The Unity event to subscribe to.</param>
        public static void AddListener(Action listener, UnityEvent unityEvent)
        {
            if (listener == null || unityEvent == null || SubscribedActions.ContainsKey(listener))
                return;

            Subscribe(listener, listener, unityEvent);
        }

        /// <summary>
        /// Adds a listener to an event of a scene object. It is let go once the scene, or the given owner, is gone.
        /// </summary>
        internal static void AddSceneListener(Action listener, UnityEvent unityEvent, UnityEngine.Object? owner = null)
        {
            if (listener == null || unityEvent == null || SubscribedActions.ContainsKey(listener))
                return;

            object wrapped = Subscribe(listener, SceneReferences.Relay(listener, owner), unityEvent);
            ForgetOnUnload(SubscribedActions, listener, wrapped, owner);
        }

        // The listener may have been removed and added to another event by then; that newer record stays.
        private static void ForgetOnUnload(IDictionary records, Delegate listener, object wrapped, UnityEngine.Object? owner)
        {
            var key = new WeakReference(listener);
            var added = new WeakReference(wrapped);
            SceneReferences.ReleaseOnUnload(() =>
            {
                if (key.Target is { } target && records[target] is { } current && ReferenceEquals(current, added.Target))
                    records.Remove(target);
            }, owner);
        }

        private static object Subscribe(Action listener, Action target, UnityEvent unityEvent)
        {
#if IL2CPPMELON
            UnityAction wrapped = target;
#else
            UnityAction wrapped = new UnityAction(target);
#endif
            unityEvent.AddListener(wrapped);
            SubscribedActions.Add(listener, wrapped);
            return wrapped;
        }

        /// <summary>
        /// Removes a listener previously added with <see cref="AddListener(Action, UnityEvent)"/>.
        /// </summary>
        /// <param name="listener">The callback to unsubscribe.</param>
        /// <param name="unityEvent">The Unity event to unsubscribe from.</param>
        public static void RemoveListener(Action listener, UnityEvent unityEvent)
        {
            if (listener == null || unityEvent == null)
                return;

            SubscribedActions.TryGetValue(listener, out object? wrappedAction);
            SubscribedActions.Remove(listener);
            if (wrappedAction == null)
                return;

            if (wrappedAction is UnityAction unityAction)
                unityEvent.RemoveListener(unityAction);
        }

        /// <summary>
        /// Adds a listener to a generic Unity event in a Mono and IL2CPP compatible manner.
        /// </summary>
        /// <typeparam name="T">The event argument type.</typeparam>
        /// <param name="listener">The callback to subscribe.</param>
        /// <param name="unityEvent">The Unity event to subscribe to.</param>
        public static void AddListener<T>(Action<T> listener, UnityEvent<T> unityEvent)
        {
            if (listener == null || unityEvent == null || SubscribedGenericActions.ContainsKey(listener))
                return;

            Subscribe(listener, listener, unityEvent);
        }

        /// <inheritdoc cref="AddSceneListener(Action, UnityEvent, UnityEngine.Object)"/>
        internal static void AddSceneListener<T>(
            Action<T> listener,
            UnityEvent<T> unityEvent,
            UnityEngine.Object? owner = null)
        {
            if (listener == null || unityEvent == null || SubscribedGenericActions.ContainsKey(listener))
                return;

            object wrapped = Subscribe(listener, SceneReferences.Relay(listener, owner), unityEvent);
            ForgetOnUnload(SubscribedGenericActions, listener, wrapped, owner);
        }

        private static object Subscribe<T>(Action<T> listener, Action<T> target, UnityEvent<T> unityEvent)
        {
#if IL2CPPMELON
            UnityAction<T> wrapped = target;
#else
            UnityAction<T> wrapped = new UnityAction<T>(target);
#endif
            unityEvent.AddListener(wrapped);
            SubscribedGenericActions.Add(listener, wrapped);
            return wrapped;
        }

        /// <summary>
        /// Removes a listener previously added with <see cref="AddListener{T}(Action{T}, UnityEvent{T})"/>.
        /// </summary>
        /// <typeparam name="T">The event argument type.</typeparam>
        /// <param name="listener">The callback to unsubscribe.</param>
        /// <param name="unityEvent">The Unity event to unsubscribe from.</param>
        public static void RemoveListener<T>(Action<T> listener, UnityEvent<T> unityEvent)
        {
            if (listener == null || unityEvent == null)
                return;

            if (!SubscribedGenericActions.TryGetValue(listener, out object? wrappedAction)
                || wrappedAction == null)
                return;

            if (wrappedAction is UnityAction<T> unityAction)
                unityEvent.RemoveListener(unityAction);
            SubscribedGenericActions.Remove(listener);
        }

        /// <summary>
        /// Adds an event-trigger entry whose callback does not need the event data.
        /// </summary>
        /// <param name="trigger">The target event-trigger component.</param>
        /// <param name="eventType">The event type to subscribe to.</param>
        /// <param name="listener">The callback invoked when the event fires.</param>
        public static void AddEventTrigger(
            EventTrigger trigger,
            EventTriggerType eventType,
            Action listener)
        {
            if (trigger == null || listener == null)
                return;

            AddEventTrigger(trigger, eventType, _ => listener());
        }

        /// <summary>
        /// Adds an event-trigger entry whose callback receives the event data.
        /// </summary>
        /// <param name="trigger">The target event-trigger component.</param>
        /// <param name="eventType">The event type to subscribe to.</param>
        /// <param name="listener">The callback invoked with the event data.</param>
        public static void AddEventTrigger(
            EventTrigger trigger,
            EventTriggerType eventType,
            Action<BaseEventData> listener)
        {
            if (trigger == null || listener == null)
                return;

            var entry = new EventTrigger.Entry { eventID = eventType };
            AddSceneListener(listener, entry.callback, trigger);
            trigger.triggers.Add(entry);
        }

        /// <summary>
        /// Removes a matching event-trigger entry and its callback.
        /// </summary>
        /// <param name="trigger">The target event-trigger component.</param>
        /// <param name="eventType">The event type to remove.</param>
        /// <param name="listener">The callback previously supplied when adding the entry.</param>
        public static void RemoveEventTrigger(
            EventTrigger trigger,
            EventTriggerType eventType,
            Action<BaseEventData> listener)
        {
            if (trigger == null || listener == null || !SubscribedGenericActions.ContainsKey(listener))
                return;

            EventTrigger.Entry? entry = trigger.triggers.
#if IL2CPPMELON
                _items.
#endif
                FirstOrDefault(candidate => candidate.eventID == eventType);
            if (entry == null)
                return;

            RemoveListener(listener, entry.callback);
            trigger.triggers.Remove(entry);
        }
    }
}
