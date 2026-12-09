using System;
using System.Collections.Generic;
using S1API.Internal.Shops;
using S1API.Logging;

namespace S1API.Shops
{
    /// <summary>
    /// Lists mod-defined options in the character customization shops.
    /// </summary>
    /// <remarks>
    /// An option registered before a shop is built is cloned in while the shop builds. An option registered later
    /// is added to the shop that already exists. Disposing the handle removes it again. All members are meant to be
    /// called from the main thread, like the rest of the game UI.
    /// </remarks>
    public static class CustomizationShops
    {
        private static readonly Log Logger = new Log("CustomizationShops");
        private static readonly List<Entry> Entries = new List<Entry>();

        // "Shop/category key" pairs already reported as missing from their shop, so a wrong category name warns once
        // per session instead of on every scene load.
        private static readonly HashSet<string> WarnedUnmatchedCategories = new HashSet<string>();

        /// <summary>
        /// INTERNAL: Receives log lines (level "debug", "warn" or "error"; message) instead of the MelonLoader log in unit tests.
        /// </summary>
        internal static Action<string, string>? LogSinkForTesting;

        /// <summary>
        /// INTERNAL: Skips touching live shop UI (used by unit tests, where no Unity runtime exists).
        /// </summary>
        internal static bool SkipLiveShopsForTesting;

        /// <summary>
        /// Lists an option in a customization shop.
        /// </summary>
        /// <param name="shop">The shop to list the option in.</param>
        /// <param name="spec">The option. It is copied; later changes to <paramref name="spec"/> have no effect.</param>
        /// <returns>
        /// A handle that removes the option when disposed, also from a shop that is already built.
        /// If the option cannot be listed (same avatar object already registered for the category) a warning is
        /// logged and a handle that does nothing is returned. A barber option in a category other than hair style or
        /// beard is refused with a warning when the shop builds, because the barbershop applies nothing for it.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="spec"/> is null.</exception>
        /// <exception cref="ArgumentException">Category, Label or AvatarObjectId is empty, or Price is negative.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="shop"/> is not a defined shop.</exception>
        public static IDisposable AddOption(CustomizationShop shop, CustomizationOptionSpec spec)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));
            if (string.IsNullOrWhiteSpace(spec.Category))
                throw new ArgumentException("Category is required.", nameof(spec));
            if (string.IsNullOrWhiteSpace(spec.Label))
                throw new ArgumentException("Label is required.", nameof(spec));
            if (string.IsNullOrWhiteSpace(spec.AvatarObjectId))
                throw new ArgumentException("AvatarObjectId is required.", nameof(spec));
            if (spec.Price < 0f)
                throw new ArgumentException("Price must not be negative.", nameof(spec));
            if (!Enum.IsDefined(typeof(CustomizationShop), shop))
                throw new ArgumentOutOfRangeException(nameof(shop), shop, "Unknown customization shop.");

            var entry = new Entry(shop, spec);
            foreach (var existing in Entries)
            {
                if (existing.Shop == shop
                    && existing.CategoryKey == entry.CategoryKey
                    && string.Equals(existing.AvatarObjectId, entry.AvatarObjectId, StringComparison.OrdinalIgnoreCase))
                {
                    Write("warn", $"Option '{spec.Label}' ({spec.AvatarObjectId}) is already registered for {shop}/{spec.Category}; the second registration is ignored.");
                    return NoopHandle.Instance;
                }
            }
            Entries.Add(entry);

            Write("debug", $"Registered option '{entry.Label}' ({entry.AvatarObjectId}) for {shop}/{entry.Category}.");
            if (!SkipLiveShopsForTesting)
                CustomizationShopBuilder.OnEntryAdded(entry);
            return new Handle(entry);
        }

        /// <summary>
        /// INTERNAL: The active entries of one shop.
        /// </summary>
        internal static List<Entry> EntriesFor(CustomizationShop shop)
        {
            var result = new List<Entry>();
            foreach (var entry in Entries)
                if (entry.Shop == shop)
                    result.Add(entry);
            return result;
        }

        /// <summary>
        /// INTERNAL: Warns once per shop and category for each entry of <paramref name="shop"/> whose category is not
        /// one of <paramref name="categoryNames"/> (the categories of a live shop UI).
        /// </summary>
        /// <param name="shop">The shop the UI belongs to.</param>
        /// <param name="categoryNames">The category names of that UI.</param>
        /// <param name="only">Checks only this entry instead of every entry of the shop.</param>
        /// <returns>True if a checked entry matches no category.</returns>
        internal static bool WarnUnmatchedCategories(CustomizationShop shop, IList<string> categoryNames, Entry? only = null)
        {
            var keys = new HashSet<string>();
            foreach (var name in categoryNames)
                keys.Add(KeyOf(name));

            bool unmatched = false;
            foreach (var entry in Entries)
            {
                if (entry.Shop != shop || (only != null && entry != only) || keys.Contains(entry.CategoryKey))
                    continue;

                unmatched = true;
                if (WarnedUnmatchedCategories.Add(shop + "/" + entry.CategoryKey))
                    Write("warn", $"Option '{entry.Label}' is not listed: the {shop} shop has no category '{entry.Category}'. Use the English category name ({string.Join(", ", categoryNames)}).");
            }
            return unmatched;
        }

        /// <summary>
        /// INTERNAL: Number of active entries (unit tests).
        /// </summary>
        internal static int ActiveCountForTesting => Entries.Count;

        /// <summary>
        /// INTERNAL: Drops all entries (unit tests).
        /// </summary>
        internal static void ResetForTesting()
        {
            Entries.Clear();
            WarnedUnmatchedCategories.Clear();
        }

        private static void Remove(Entry entry)
        {
            if (!Entries.Remove(entry))
                return;

            Write("debug", $"Removed option '{entry.Label}' ({entry.AvatarObjectId}) from {entry.Shop}/{entry.Category}.");
            if (!SkipLiveShopsForTesting)
                CustomizationShopBuilder.OnEntryRemoved(entry);
        }

        internal static void Write(string level, string message)
        {
            if (LogSinkForTesting != null)
            {
                LogSinkForTesting(level, message);
                return;
            }

            switch (level)
            {
                case "error": Logger.Error(message); break;
                case "warn": Logger.Warning(message); break;
                default: Logger.Debug(message); break;
            }
        }

        /// <summary>
        /// INTERNAL: One registered option, copied from its spec.
        /// </summary>
        internal sealed class Entry
        {
            internal Entry(CustomizationShop shop, CustomizationOptionSpec spec)
            {
                Shop = shop;
                Category = spec.Category.Trim();
                CategoryKey = KeyOf(spec.Category);
                Label = spec.Label;
                Price = spec.Price;
                AvatarObjectId = spec.AvatarObjectId.Trim();
            }

            internal CustomizationShop Shop { get; }
            internal string Category { get; }
            internal string CategoryKey { get; }
            internal string Label { get; }
            internal float Price { get; }
            internal string AvatarObjectId { get; }
        }

        /// <summary>
        /// INTERNAL: Category names compare ignoring case, spaces and underscores ("Left Arm" equals "leftarm").
        /// </summary>
        internal static string KeyOf(string? name) =>
            (name ?? string.Empty).Replace(" ", string.Empty).Replace("_", string.Empty).ToLowerInvariant();

        private sealed class Handle : IDisposable
        {
            private Entry? _entry;

            internal Handle(Entry entry) => _entry = entry;

            public void Dispose()
            {
                var entry = _entry;
                _entry = null;
                if (entry != null)
                    Remove(entry);
            }
        }

        private sealed class NoopHandle : IDisposable
        {
            internal static readonly NoopHandle Instance = new NoopHandle();

            public void Dispose()
            {
            }
        }
    }
}
