using System;
using UnityEngine.Events;
using UnityEngine.EventSystems;
#if IL2CPPMELON
using NativeAction = Il2CppSystem.Action;
#else
using NativeAction = System.Action;
#endif

namespace S1API.Internal.Abstraction
{
    /// <summary>
    /// Provides the internal implementation for cross-runtime Unity event subscriptions.
    /// </summary>
    [Obsolete("Use S1API.Utils.EventHelper instead. This compatibility type will be hidden from public usage in a future update.")]
    public static class EventHelper
    {
        internal static void AddListener(Action listener, object owner, string eventName, Action<NativeAction> subscribe)
        {
            if (listener == null)
                return;

            var subscriptions = EventSubscriptions.For(owner, create: true)!;
            if (subscriptions.ContainsKey((listener, eventName)))
                return;

            NativeAction wrapped = listener;
            subscribe(wrapped);
            subscriptions.Add((listener, eventName), wrapped);
        }

        internal static void RemoveListener(Action listener, object owner, string eventName, Action<NativeAction> unsubscribe)
        {
            if (listener == null)
                return;

            var subscriptions = EventSubscriptions.For(owner, create: false);
            if (subscriptions == null || !subscriptions.TryGetValue((listener, eventName), out object? wrapped))
                return;

            unsubscribe((NativeAction)wrapped);
            subscriptions.Remove((listener, eventName));
        }

        /// <summary>
        /// Drops the records of events the game has already destroyed.
        /// </summary>
        internal static void ForgetCollectedEvents() => EventSubscriptions.Sweep();

        /// <summary>
        /// Adds a listener to a Unity event in a Mono and IL2CPP compatible manner.
        /// </summary>
        /// <param name="listener">The callback to subscribe.</param>
        /// <param name="unityEvent">The Unity event to subscribe to.</param>
        public static void AddListener(Action listener, UnityEvent unityEvent)
        {
            if (listener == null || unityEvent == null)
                return;

            var subscriptions = EventSubscriptions.For(unityEvent, create: true)!;
            if (subscriptions.ContainsKey((listener, null)))
                return;

#if IL2CPPMELON
            UnityAction wrapped = listener;
#else
            UnityAction wrapped = new UnityAction(listener);
#endif
            unityEvent.AddListener(wrapped);
            subscriptions.Add((listener, null), wrapped);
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

            var subscriptions = EventSubscriptions.For(unityEvent, create: false);
            if (subscriptions == null || !subscriptions.TryGetValue((listener, null), out object? wrappedAction))
                return;

            subscriptions.Remove((listener, null));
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
            if (listener == null || unityEvent == null)
                return;

            var subscriptions = EventSubscriptions.For(unityEvent, create: true)!;
            if (subscriptions.ContainsKey((listener, null)))
                return;

#if IL2CPPMELON
            UnityAction<T> wrapped = listener;
#else
            UnityAction<T> wrapped = new UnityAction<T>(listener);
#endif
            unityEvent.AddListener(wrapped);
            subscriptions.Add((listener, null), wrapped);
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

            var subscriptions = EventSubscriptions.For(unityEvent, create: false);
            if (subscriptions == null || !subscriptions.TryGetValue((listener, null), out object? wrappedAction))
                return;

            subscriptions.Remove((listener, null));
            if (wrappedAction is UnityAction<T> unityAction)
                unityEvent.RemoveListener(unityAction);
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
            AddListener(listener, entry.callback);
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
            if (trigger == null || listener == null)
                return;

            for (int i = 0; i < trigger.triggers.Count; i++)
            {
                EventTrigger.Entry entry = trigger.triggers[i];
                if (entry == null || entry.eventID != eventType
                    || EventSubscriptions.For(entry.callback, create: false)?.ContainsKey((listener, null)) != true)
                    continue;

                RemoveListener(listener, entry.callback);
                trigger.triggers.RemoveAt(i);
                return;
            }
        }
    }
}
