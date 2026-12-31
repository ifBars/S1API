#if (IL2CPPMELON)
using Il2CppInterop.Runtime;
using S1Quests = Il2CppScheduleOne.Quests;
using S1Economy = Il2CppScheduleOne.Economy;
using S1NPCs = Il2CppScheduleOne.NPCs;
using S1NPCsSchedules = Il2CppScheduleOne.NPCs.Schedules;
using S1NPCsBehaviour = Il2CppScheduleOne.NPCs.Behaviour;
using S1Items = Il2CppScheduleOne.ItemFramework;
using S1Messaging = Il2CppScheduleOne.Messaging;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using S1UIPhoneMessages = Il2CppScheduleOne.UI.Phone.Messages;
using S1Money = Il2CppScheduleOne.Money;
using NativeDealerRecruitedAction = Il2CppSystem.Action<Il2CppScheduleOne.Economy.Dealer>;
#elif MONOMELON
using S1Quests = ScheduleOne.Quests;
using S1NPCs = ScheduleOne.NPCs;
using S1Economy = ScheduleOne.Economy;
using S1NPCsSchedules = ScheduleOne.NPCs.Schedules;
using S1NPCsBehaviour = ScheduleOne.NPCs.Behaviour;
using S1Items = ScheduleOne.ItemFramework;
using S1Messaging = ScheduleOne.Messaging;
using S1DevUtilities = ScheduleOne.DevUtilities;
using S1UIPhoneMessages = ScheduleOne.UI.Phone.Messages;
using S1Money = ScheduleOne.Money;
using NativeDealerRecruitedAction = System.Action<ScheduleOne.Economy.Dealer>;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using MelonLoader;
using S1API.Economy;
using S1API.Internal.Abstraction;
using S1API.Internal.Utils;
using S1API.Map;
#if (IL2CPPMELON)
using Il2CppFishNet;
using Il2CppFishNet.Managing;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
#elif MONOMELON
using FishNet;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using ScheduleOne.Economy;
using S1API.Entities.Dealer;
#endif

namespace S1API.Entities
{
    /// <summary>
    /// Modder-facing dealer wrapper for an NPC. Provides helpers to configure and interact with dealer behavior,
    /// including customer assignment, cash management, and contract handling. Dealer configuration must be done in <see cref="NPC.ConfigurePrefab"/>.
    /// </summary>
    /// <remarks>
    /// Use this to enable NPCs to act as dealers that sell products to assigned customers.
    /// Subscribe to events like <see cref="OnRecruited"/> and <see cref="OnContractAccepted"/> for dynamic dealer interactions.
    /// </remarks>
    public sealed class NPCDealer
    {
        internal readonly NPC NPC;
        private static readonly Logging.Log Logger = new Logging.Log("NPCDealer");
        private readonly ManagedEventRegistrationTracker<NativeDealerRecruitedAction> _dealerRecruitedHandlers = new ManagedEventRegistrationTracker<NativeDealerRecruitedAction>();
        private Action? _contractAcceptedHandlers;
        private bool _contractAcceptedHooked;
        private Action<NPCRelationship.UnlockType, bool>? _relationshipUnlockedHandler;
        private S1Messaging.MSGConversation? _conversationUiRefreshHooked;

        internal NPCDealer(NPC npc)
        {
            NPC = npc;
            // Do not assume Dealer exists; prefab may omit it by design
        }

        /// <summary>
        /// Clears stale delegates from the static Dealer.onDealerRecruited field.
        /// Must be called on scene change to prevent dead wrapper delegates from accumulating.
        /// </summary>
        internal static void ClearStaticDelegates()
        {
            try
            {
                Internal.Utils.ReflectionUtils.TrySetStaticFieldOrProperty(
                    typeof(S1Economy.Dealer),
                    "onDealerRecruited",
                    null);
            }
            catch { }
        }

        /// <summary>
        /// Returns whether this NPC currently has dealer functionality.
        /// </summary>
        public bool IsDealer => Component != null;

        /// <summary>
        /// Ensures this NPC has dealer functionality, initializing it if present.
        /// </summary>
        /// <remarks>
        /// Note: Since Dealer inherits from NPC in the base game (not a component), this will only work
        /// if the wrapped NPC is already a Dealer instance. For custom NPCs created via S1API,
        /// dealer functionality must be declared at prefab creation time by overriding <see cref="NPC.IsDealer"/>.
        /// This method is called automatically when a dealer NPC spawns.
        /// </remarks>
        public void EnsureDealer()
        {
            if (Component == null)
            {
                Logger.Warning($"Dealer component not present on NPC prefab for {NPC.ID}. Override NPC.IsDealer to return true.");
                return;
            }
            
            try
            {
                // Ensure Dealer category is set for messaging app
                EnsureDealerCategory();
                
                WireCoreReferences(Component);
                InitializeRuntimeState(Component);
                EnsureUnityEvents(Component);
                TryNetworkInitialize(Component);
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in EnsureDealer for {NPC.ID}: {ex.Message}");
                Logger.Warning($"Stack trace: {ex.StackTrace}");
            }
        }

        /// <summary>
        /// Ensures the NPC has the Dealer category set for the messaging app.
        /// Removes Customer category if present, as dealers should only show as dealers.
        /// </summary>
        private void EnsureDealerCategory()
        {
            try
            {
                bool isUnlocked = NPC.Relationship.IsUnlocked;
                NPC.SetConversationCategory(
                    S1Messaging.EConversationCategory.Dealer,
                    ensureUi: ShouldEnsureConversationUi(isUnlocked));
                EnsureRelationshipUnlockHook();

                if (NPC.S1NPC.MSGConversation != null)
                {
                    TryHookConversationUIRefresh(NPC.S1NPC.MSGConversation);
                    HideLockedEmptyConversation();
                    RefreshDealerCategoryBadge();
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in EnsureDealerCategory for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Ensure we retry the badge refresh after the conversation UI definitely exists.
        /// The key issue: MSGConversation.CreateUI() is called lazily (on first message/load/etc),
        /// and it bakes the category badge from Categories[0] at creation time.
        /// We need to detect when UI is created and immediately refresh the badge.
        /// </summary>
        private void TryHookConversationUIRefresh(object convoObj)
        {
            try
            {
                var convo = convoObj as S1Messaging.MSGConversation;
                if (convo == null) return;

                // Check if UI already exists (field on Mono, property on IL2CPP)
                if (Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(convo, "uiCreated") is bool created && created)
                {
                    // UI already exists, refresh immediately
                    RefreshDealerCategoryBadge();
                }

                if (ReferenceEquals(_conversationUiRefreshHooked, convo))
                    return;

                // Hook onLoaded (called after UI is loaded from save)
                var prevLoaded = convo.onLoaded;
                convo.onLoaded = global::S1API.Internal.Lifecycle.SceneReferences.Relay(() =>
                {
                    try { prevLoaded?.Invoke(); } catch { }
                    HideLockedEmptyConversation();
                    RefreshDealerCategoryBadge();
                });

                // Hook onConversationOpened (called when player opens conversation)
                var prevOpened = convo.onConversationOpened;
                convo.onConversationOpened = global::S1API.Internal.Lifecycle.SceneReferences.Relay(() =>
                {
                    try { prevOpened?.Invoke(); } catch { }
                    RefreshDealerCategoryBadge();
                });

                _conversationUiRefreshHooked = convo;
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in TryHookConversationUIRefresh: {ex.Message}");
            }
        }

        private void EnsureRelationshipUnlockHook()
        {
            _relationshipUnlockedHandler ??= (_, _) => ShowConversationAfterUnlock();

            NPC.Relationship.OnUnlocked -= _relationshipUnlockedHandler;
            NPC.Relationship.OnUnlocked += _relationshipUnlockedHandler;
        }

        private void ShowConversationAfterUnlock()
        {
            try
            {
                NPC.SetConversationCategory(
                    S1Messaging.EConversationCategory.Dealer,
                    ensureUi: true);

                var conversation = NPC.S1NPC.MSGConversation;
                if (conversation == null)
                    return;

                conversation.SetIsKnown(true);
                conversation.SetEntryVisibility(true);
                TryHookConversationUIRefresh(conversation);
                RefreshDealerCategoryBadge();
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception showing dealer conversation after unlock for {NPC.ID}: {ex.Message}");
            }
        }

        private void HideLockedEmptyConversation()
        {
            var conversation = NPC.S1NPC.MSGConversation;
            if (conversation == null)
                return;

            bool uiCreated =
                Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(conversation, "uiCreated") is bool created
                && created;
            int messageCount =
                (Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(conversation, "_messageHistory") as System.Collections.ICollection)?.Count ?? 0;
            int messageChainCount =
                (Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(conversation, "_messageChainHistory") as System.Collections.ICollection)?.Count ?? 0;
            int responseCount = conversation.currentResponses?.Count ?? 0;
            if (!ShouldHideLockedConversation(
                    NPC.Relationship.IsUnlocked,
                    uiCreated,
                    messageCount,
                    messageChainCount,
                    responseCount))
            {
                return;
            }

            bool conversationCanBeHidden = NPC.ConversationCanBeHidden;
            try
            {
                if (!conversationCanBeHidden)
                    NPC.ConversationCanBeHidden = true;

                conversation.SetEntryVisibility(false);
            }
            finally
            {
                if (!conversationCanBeHidden)
                    NPC.ConversationCanBeHidden = false;
            }
        }

        internal static bool ShouldHideLockedConversation(
            bool relationshipUnlocked,
            bool uiCreated,
            int messageCount,
            int messageChainCount,
            int responseCount) =>
            !relationshipUnlocked
            && uiCreated
            && messageCount == 0
            && messageChainCount == 0
            && responseCount == 0;

        /// <summary>
        /// Chooses the dealer category badge text the way game 0.4.8's <c>MessagesApp.CreateConversationUI</c> does
        /// (<c>CategoryInfo.TagLabel</c>), falling back to the first letter of the category name, then "D".
        /// </summary>
        internal static string ResolveCategoryBadgeLabel(string? tagLabel, string? categoryName)
        {
            if (!string.IsNullOrEmpty(tagLabel))
                return tagLabel!;

            return !string.IsNullOrEmpty(categoryName) ? categoryName![0].ToString() : "D";
        }

        internal static bool ShouldEnsureConversationUi(bool relationshipUnlocked) =>
            relationshipUnlocked;

        internal void Cleanup()
        {
            if (_relationshipUnlockedHandler != null)
            {
                NPC.Relationship.OnUnlocked -= _relationshipUnlockedHandler;
                _relationshipUnlockedHandler = null;
            }

            _conversationUiRefreshHooked = null;
        }

        /// <summary>
        /// Refresh the category badge on the existing conversation entry to ensure Dealer icon/label/color are shown.
        /// Mirrors MessagesApp.CreateConversationUI category setup.
        /// </summary>
        private void RefreshDealerCategoryBadge()
        {
            try
            {
                var convo = NPC.S1NPC.MSGConversation;
                if (convo == null)
                {
                    return;
                }
                var entry = Utils.ReflectionUtils.TryGetFieldOrProperty(convo, "entry") as RectTransform;
                if (entry == null)
                {
                    return;
                }

                // Resolve category info from MessagesApp for Dealer
                var app = S1DevUtilities.PlayerSingleton<S1UIPhoneMessages.MessagesApp>.Instance;
                if (app == null)
                {
                    return;
                }
                var info = app.GetCategoryInfo(S1Messaging.EConversationCategory.Dealer);
                if (info == null)
                {
                    return;
                }

                // GetComponent instead of an `as` cast: on IL2CPP, Find returns a Transform wrapper that never casts.
                var categoryRect = entry.Find("Category")?.GetComponent<RectTransform>();
                if (categoryRect == null)
                {
                    try
                    {
                        for (int i = 0; i < entry.childCount; i++)
                        {
                            var child = entry.GetChild(i);
                            if (child.name != null && child.name.Contains("Category"))
                            {
                                categoryRect = child.GetComponent<RectTransform>();
                            }
                        }
                    }
                    catch { }
                    if (categoryRect == null)
                        return;
                }
                // Game 0.4.8 draws the entry's Name and Category/Label with TextMeshPro, so look them up through
                // UiTextUtils, which also accepts the legacy Text component.
                var label = categoryRect.Find("Label")?.GetComponent<RectTransform>();
                var image = categoryRect.GetComponent<Image>();
                if (label == null || image == null
                    || !Internal.Utils.UiTextUtils.TryGetPreferredWidth(entry.Find("Name"), out float nameWidth)
                    || !Internal.Utils.UiTextUtils.TrySetText(label, ResolveCategoryBadgeLabel(info.TagLabel, info.Name)))
                    return;

                LayoutRebuilder.ForceRebuildLayoutImmediate(label);
                image.color = info.Color;
                categoryRect.anchoredPosition = new Vector2(225f + nameWidth, categoryRect.anchoredPosition.y);
                categoryRect.gameObject.SetActive(true);
            }
            catch
            {
                // best-effort UI refresh; avoid throwing from API layer
            }
        }

        /// <summary>
        /// Marks this dealer as recruited (hired by the player).
        /// </summary>
        public void RecruitDealer()
        {
            EnsureDealer();
            if (Component == null)
                return;

            try
            {
                // Call InitialRecruitment ServerRpc
                Component.InitialRecruitment();
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in RecruitDealer for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Marks this dealer as recommended (by another NPC).
        /// </summary>
        public void MarkAsRecommended()
        {
            EnsureDealer();
            if (Component == null)
                return;

            try
            {
                Component.MarkAsRecommended();
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in MarkAsRecommended for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Assigns a customer to this dealer.
        /// </summary>
        public void AssignCustomer(NPC customer)
        {
            EnsureDealer();
            if (Component == null || customer == null)
                return;

            try
            {
                Component.AddCustomer_Server(customer.ID);

                // Best-effort local wiring so both sides have AssignedDealer set immediately
                try
                {
                    var custComponent = customer.gameObject.GetComponent<S1Economy.Customer>();
                    if (custComponent != null && custComponent.AssignedDealer == null)
                    {
                        Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(custComponent, "AssignedDealer", Component);
                    }
                }
                catch { }
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in AssignCustomer for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Removes a customer assignment from this dealer.
        /// </summary>
        public void RemoveCustomer(NPC customer)
        {
            EnsureDealer();
            if (Component == null || customer == null)
                return;

            try
            {
                Component.SendRemoveCustomer(customer.ID);
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in RemoveCustomer for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the current cash balance held by this dealer.
        /// </summary>
        public float GetCash()
        {
            EnsureDealer();
            if (Component == null)
                return 0f;

            try
            {
                var cash = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(Component, "Cash");
                if (cash != null && cash is float cashValue)
                    return cashValue;
                return 0f;
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in GetCash for {NPC.ID}: {ex.Message}");
                return 0f;
            }
        }

        /// <summary>
        /// Changes the dealer's cash balance by the specified amount.
        /// </summary>
        public void ChangeCash(float amount)
        {
            EnsureDealer();
            if (Component == null)
                return;

            try
            {
                Component.ChangeCash(amount);
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in ChangeCash for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Collects all cash from the dealer and transfers it to the player.
        /// </summary>
        public void CollectCash()
        {
            EnsureDealer();
            if (Component == null)
                return;

            try
            {
                // Find the CollectCash method via reflection
                var collectCashMethod = typeof(S1Economy.Dealer).GetMethod("CollectCash", 
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (collectCashMethod != null)
                {
                    collectCashMethod.Invoke(Component, null);
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in CollectCash for {NPC.ID}: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets whether the dealer has been recruited.
        /// </summary>
        public bool IsRecruited()
        {
            EnsureDealer();
            if (Component == null)
                return false;

            try
            {
                var recruited = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(Component, "IsRecruited");
                if (recruited != null && recruited is bool recruitedValue)
                    return recruitedValue;
                return false;
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in IsRecruited for {NPC.ID}: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Gets whether the dealer has been recommended.
        /// </summary>
        public bool HasBeenRecommended()
        {
            EnsureDealer();
            if (Component == null)
                return false;

            try
            {
                var recommended = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(Component, "HasBeenRecommended");
                if (recommended != null && recommended is bool recommendedValue)
                    return recommendedValue;
                return false;
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in HasBeenRecommended for {NPC.ID}: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Gets the list of assigned customers.
        /// </summary>
        public List<NPC> GetAssignedCustomers()
        {
            EnsureDealer();
            List<NPC> result = new List<NPC>();
            if (Component == null)
                return result;

            try
            {
#if MONOMELON
                var assignedCustomersProperty = typeof(S1Economy.Dealer).GetProperty("AssignedCustomers", BindingFlags.Public | BindingFlags.Instance);
                if (assignedCustomersProperty != null)
                {
                    var customers = assignedCustomersProperty.GetValue(Component) as System.Collections.IEnumerable;
                    if (customers != null)
                    {
                        foreach (var customer in customers)
                        {
                            var npcProp = customer.GetType().GetProperty("NPC");
                            if (npcProp != null)
                            {
                                var npc = npcProp.GetValue(customer) as S1NPCs.NPC;
                                if (npc != null)
                                {
                                    // Find the S1API NPC wrapper for this base NPC
                                    var apiNPC = NPC.All.FirstOrDefault(n => n.S1NPC == npc);
                                    if (apiNPC != null)
                                        result.Add(apiNPC);
                                }
                            }
                        }
                    }
                }
#else
                foreach (var customer in Component.AssignedCustomers)
                {
                    if (customer?.NPC != null)
                    {
                        // Find the S1API NPC wrapper for this base NPC
                        var apiNPC = NPC.All.FirstOrDefault(n => n.S1NPC == customer.NPC);
                        if (apiNPC != null)
                            result.Add(apiNPC);
                    }
                }
#endif
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in GetAssignedCustomers for {NPC.ID}: {ex.Message}");
            }
            return result;
        }

        /// <summary>
        /// Gets or sets the home building for this dealer.
        /// </summary>
        public Map.Building? Home
        {
            get
            {
                EnsureDealer();
                if (Component == null)
                    return null;

                try
                {
                    var homeBuilding = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(Component, "Home");
                    if (homeBuilding == null)
                        return null;

                    // Get the building name from the NPCEnterableBuilding
                    var buildingName = Internal.Map.BuildingNames.GetKey(homeBuilding);
                    if (string.IsNullOrEmpty(buildingName))
                        return null;

                    // Find the Building wrapper by name
                    return Map.Building.GetByName(buildingName);
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception in Home getter for {NPC.ID}: {ex.Message}");
                    return null;
                }
            }
            set
            {
                EnsureDealer();
                if (Component == null)
                {
                    Logger.Warning($"Cannot set Home for {NPC.ID}: Dealer component not available.");
                    return;
                }

                try
                {
                    object? homeBuilding = null;
                    if (value != null)
                    {
                        // Resolve the underlying game building object
                        homeBuilding = value.ResolveGameBuilding();
                        if (homeBuilding == null)
                        {
                            Logger.Warning($"Cannot set Home for {NPC.ID}: Building '{value.Name}' could not be resolved.");
                            return;
                        }
                    }

                    // Set the Home field/property on the Dealer component
                    Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(Component, "Home", homeBuilding);

                    // Sync HomeEvent.Building — Dealer.Awake() does this but runs before
                    // Home is set for S1API NPCs, so we must do it here too.
                    try
                    {
#if MONOMELON
                        var homeEventField = typeof(S1Economy.Dealer).GetField("HomeEvent", BindingFlags.Public | BindingFlags.Instance);
#else
                        var homeEventField = typeof(S1Economy.Dealer).GetProperty("HomeEvent", BindingFlags.Public | BindingFlags.Instance);
#endif
                        var homeEvent = homeEventField?.GetValue(Component);
                        if (homeEvent != null)
                        {
                            Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(homeEvent, "Building", homeBuilding);
                        }
                    }
                    catch { }
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception in Home setter for {NPC.ID}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// INTERNAL: Direct access to underlying dealer instance.
        /// Since Dealer inherits from NPC, we check if the wrapped NPC is a Dealer instance.
        /// </summary>
        internal S1Economy.Dealer? Component
        {
            get
            {
                // First try: if S1NPC is already a Dealer instance (from Dealer prefab)
                var dealerAsNpc = NPC.S1NPC as S1Economy.Dealer;
                if (dealerAsNpc != null)
                    return dealerAsNpc;
                
                // Fallback: try GetComponent in case Dealer is a separate component
                return NPC.gameObject.GetComponent<S1Economy.Dealer>();
            }
        }

        /// <summary>
        /// INTERNAL: Ensures the newly added Dealer component is initialized with FishNet.
        /// Safe to call before or after the NPC NetworkObject is spawned.
        /// </summary>
        private void TryNetworkInitialize(S1Economy.Dealer dealer)
        {
            if (dealer == null)
                return;
            try
            {
                // Directly set FishNet caches instead of calling NetworkInitializeIfDisabled.
                var transportManager = InstanceFinder.TransportManager;
                var networkObject = NPC.gameObject.GetComponent<NetworkObject>();
                if (transportManager == null || networkObject == null)
                    return;

                SetNonPublicInstanceField(dealer, "_transportManagerCache", transportManager);
                SetNonPublicInstanceField(dealer, "_networkObjectCache", networkObject);
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in TryNetworkInitialize for {NPC.ID}: {ex.Message}");
                Logger.Warning($"Stack trace: {ex.StackTrace}");
            }
        }

        /// <summary>
        /// INTERNAL: Wires basic references Dealer expects when added at runtime.
        /// </summary>
        private void WireCoreReferences(S1Economy.Dealer dealer)
        {
            try
            {
                // Dealer inherits from NPC, so it should already have the NPC reference
                // But we ensure it's wired correctly
                if (dealer != null && dealer != NPC.S1NPC as S1Economy.Dealer)
                {
                    // If dealer is not the same instance as NPC, we need to wire references
                    // This is a fallback for edge cases
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception in WireCoreReferences for {NPC.ID}: {ex.Message}");
                Logger.Warning($"Stack trace: {ex.StackTrace}");
            }
        }

        private void InitializeRuntimeState(S1Economy.Dealer dealer)
        {
            try
            {
                // Ensure contract/assignment lists exist before any contract RPCs run
                try
                {
                    var assignedCustomersObj = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(dealer, "AssignedCustomers");
                    if (assignedCustomersObj == null)
                    {
                        Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(dealer, "AssignedCustomers",
#if IL2CPPMELON
                            new Il2CppSystem.Collections.Generic.List<S1Economy.Customer>()
#else
                            new System.Collections.Generic.List<S1Economy.Customer>()
#endif
                        );
                    }

                    var activeContractsObj = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(dealer, "ActiveContracts");
                    if (activeContractsObj == null)
                    {
                        Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(dealer, "ActiveContracts",
#if IL2CPPMELON
                            new Il2CppSystem.Collections.Generic.List<S1Quests.Contract>()
#else
                            new System.Collections.Generic.List<S1Quests.Contract>()
#endif
                        );
                    }
                }
                catch { /* best effort to prevent null lists */ }

                // Initialize overflow slots if not already initialized
#if MONOMELON
                var overflowSlotsField = typeof(S1Economy.Dealer).GetField("overflowSlots", BindingFlags.NonPublic | BindingFlags.Instance);
                if (overflowSlotsField != null)
                {
                    var overflowSlots = overflowSlotsField.GetValue(dealer) as S1Items.ItemSlot[];
                    if (overflowSlots == null || overflowSlots.Length == 0)
                    {
                        // Create overflow slots
                        overflowSlots = new S1Items.ItemSlot[10];
                        for (int i = 0; i < 10; i++)
                        {
                            overflowSlots[i] = new S1Items.ItemSlot();
                            overflowSlots[i].SetSlotOwner(dealer);
                        }
                        overflowSlotsField.SetValue(dealer, overflowSlots);
                    }
                }
#else
                var overflowSlots = dealer.overflowSlots;
                if (overflowSlots == null || overflowSlots.Length == 0)
                {
                    overflowSlots = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<S1Items.ItemSlot>(10);
                    for (int i = 0; i < 10; i++)
                    {
                        overflowSlots[i] = new S1Items.ItemSlot();
                        overflowSlots[i].SetSlotOwner(dealer.Cast<S1Items.IItemSlotOwner>());
                    }
                    dealer.overflowSlots = overflowSlots;
                }
#endif

                // Ensure DealerAttendDealBehaviour exists (replaced NPCSignal_HandleDeal in v0.4.2f4)
                try
                {
                    var behaviour = Internal.Utils.ReflectionUtils.TryGetFieldOrProperty(
                        dealer,
                        "_attendDealBehaviour") as S1NPCsBehaviour.DealerAttendDealBehaviour;
                    if (behaviour == null)
                    {
                        // Get or create NPCBehaviour manager
                        var npcBehaviour = NPC.gameObject.GetComponentInChildren<S1NPCsBehaviour.NPCBehaviour>(true);
                        if (npcBehaviour == null)
                        {
                            var behGo = new GameObject("NPCBehaviour");
                            behGo.transform.SetParent(NPC.gameObject.transform, false);
                            npcBehaviour = behGo.AddComponent<S1NPCsBehaviour.NPCBehaviour>();
                        }

                        behaviour = NPC.gameObject.GetComponentInChildren<S1NPCsBehaviour.DealerAttendDealBehaviour>(true);
                        if (behaviour == null)
                        {
                            var go = new GameObject("DealerAttendDealBehaviour");
                            go.SetActive(false);
                            go.transform.SetParent(npcBehaviour.transform, false);
                            behaviour = go.AddComponent<S1NPCsBehaviour.DealerAttendDealBehaviour>();
                        }
                        Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(behaviour, "beh", npcBehaviour);
                        Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(npcBehaviour, "Npc", dealer);
                        Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(
                            dealer,
                            "_attendDealBehaviour",
                            behaviour);
                    }
                    behaviour.gameObject.SetActive(NPCPrefabBuilder.BehaviourObjectsRemainActive);
                    behaviour.Name = "Attend deal";
                    behaviour.Priority = NPCPrefabBuilder.DealerAttendDealPriority;
                }
                catch { /* ignore */ }

                // Ensure HomeEvent exists
                try
                {
#if MONOMELON
                    var homeEventField = typeof(S1Economy.Dealer).GetField("HomeEvent", BindingFlags.Public | BindingFlags.Instance);
#else
                    var homeEventField = typeof(S1Economy.Dealer).GetProperty("HomeEvent", BindingFlags.Public | BindingFlags.Instance);
#endif
                    var homeEvent = homeEventField?.GetValue(dealer) as S1NPCsSchedules.NPCEvent_StayInBuilding;
                    if (homeEvent == null
                        || !NPCPrefabBuilder.IsDealerHomeEventName(homeEvent.gameObject?.name))
                    {
                        var sched = NPC.gameObject.GetComponentInChildren<S1NPCs.NPCScheduleManager>(true);
                        if (sched != null)
                        {
                            homeEvent = NPC.gameObject
                                .GetComponentsInChildren<S1NPCsSchedules.NPCEvent_StayInBuilding>(true)
                                .FirstOrDefault(action =>
                                    NPCPrefabBuilder.IsDealerHomeEventName(action?.gameObject?.name));
                            if (homeEvent == null)
                            {
                                var go = new GameObject(NPCPrefabBuilder.DealerHomeEventName);
                                go.transform.SetParent(sched.transform, false);
                                homeEvent = go.AddComponent<S1NPCsSchedules.NPCEvent_StayInBuilding>();
                                go.SetActive(false);
                            }
                            Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(homeEvent, "npc", dealer);
                            Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(homeEvent, "schedule", sched);
                            homeEventField?.SetValue(dealer, homeEvent);
                        }
                    }
                }
                catch { /* ignore */ }
            }
            catch (Exception)
            {
                // ignore; best-effort runtime init
            }
        }

        /// <summary>
        /// INTERNAL: Ensure UnityEvents are allocated so runtime wiring does not NRE.
        /// </summary>
        private void EnsureUnityEvents(S1Economy.Dealer dealer)
        {
            try
            {
                // onRecommended
#if MONOMELON
                var onRecommendedField = typeof(S1Economy.Dealer).GetField("onRecommended", BindingFlags.Public | BindingFlags.Instance);
                var onContractAcceptedField = typeof(S1Economy.Dealer).GetField("onContractAccepted", BindingFlags.Public | BindingFlags.Instance);
#else
                var onRecommendedField = typeof(S1Economy.Dealer).GetProperty("onRecommended", BindingFlags.Public | BindingFlags.Instance);
                var onContractAcceptedField = typeof(S1Economy.Dealer).GetProperty("onContractAccepted", BindingFlags.Public | BindingFlags.Instance);
#endif
                if (onRecommendedField != null && onRecommendedField.GetValue(dealer) == null)
                {
                    onRecommendedField.SetValue(dealer, new UnityEvent());
                }

                // onContractAccepted (Action, not UnityEvent)
                if (onContractAcceptedField != null && onContractAcceptedField.GetValue(dealer) == null)
                {
                    onContractAcceptedField.SetValue(dealer, new Action(() => { }));
                }
            }
            catch (Exception)
            {
                // ignore: best-effort to prevent null UnityEvents
            }
        }

        /// <summary>
        /// Subscribe to dealer recruited event.
        /// </summary>
        public event Action OnRecruited
        {
            add
            {
                EnsureDealer();
                if (Component == null || value == null) return;

                try
                {
                    Action<S1Economy.Dealer> managedWrapper = dealer =>
                    {
                        if (dealer != Component)
                            return;
                        try { value(); }
                        catch (Exception ex) { Logger.Warning($"Exception in OnRecruited handler for {NPC.ID}: {ex.Message}"); }
                    };

#if IL2CPPMELON
                    var wrapper = DelegateSupport.ConvertDelegate<NativeDealerRecruitedAction>(global::S1API.Internal.Lifecycle.SceneReferences.Relay(managedWrapper))
                        ?? throw new InvalidOperationException("Failed to create IL2CPP dealer recruitment delegate.");
                    var existingValue = S1Economy.Dealer.onDealerRecruited;
                    var combined = existingValue != null
                        ? Il2CppSystem.Delegate.Combine(existingValue, wrapper).Cast<NativeDealerRecruitedAction>()
                        : wrapper;
                    S1Economy.Dealer.onDealerRecruited = combined;
#else
                    NativeDealerRecruitedAction wrapper = managedWrapper;
                    var existingValue = Internal.Utils.ReflectionUtils.TryGetStaticFieldOrProperty(
                        typeof(S1Economy.Dealer),
                        "onDealerRecruited") as NativeDealerRecruitedAction;
                    var combined = existingValue != null
                        ? (NativeDealerRecruitedAction)Delegate.Combine(existingValue, wrapper)
                        : wrapper;
                    Internal.Utils.ReflectionUtils.TrySetStaticFieldOrProperty(
                        typeof(S1Economy.Dealer),
                        "onDealerRecruited",
                        combined);
#endif
                    _dealerRecruitedHandlers.Add(value, wrapper);
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception wiring OnRecruited for {NPC.ID}: {ex.Message}");
                }
            }
            remove
            {
                if (value == null)
                    return;

                if (!_dealerRecruitedHandlers.TryTakeLast(value, out var wrapper))
                    return;
                try
                {
#if IL2CPPMELON
                    var existingValue = S1Economy.Dealer.onDealerRecruited;
                    if (existingValue == null)
                        return;

                    var remaining = Il2CppSystem.Delegate.Remove(existingValue, wrapper);
                    S1Economy.Dealer.onDealerRecruited = remaining?.Cast<NativeDealerRecruitedAction>();
#else
                    var existingValue = Internal.Utils.ReflectionUtils.TryGetStaticFieldOrProperty(
                        typeof(S1Economy.Dealer),
                        "onDealerRecruited") as NativeDealerRecruitedAction;
                    if (existingValue == null)
                        return;

                    var remaining = (NativeDealerRecruitedAction?)Delegate.Remove(existingValue, wrapper);
                    Internal.Utils.ReflectionUtils.TrySetStaticFieldOrProperty(
                        typeof(S1Economy.Dealer),
                        "onDealerRecruited",
                        remaining);
#endif
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception removing OnRecruited handler for {NPC.ID}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Subscribe to contract accepted event.
        /// </summary>
        public event Action OnContractAccepted
        {
            add
            {
                EnsureDealer();
                if (Component == null || value == null) return;
                EnsureContractAcceptedHook();
                _contractAcceptedHandlers += value;
            }
            remove
            {
                if (value == null) return;
                _contractAcceptedHandlers -= value;
            }
        }

        private void EnsureContractAcceptedHook()
        {
            if (_contractAcceptedHooked || Component == null)
                return;

            try
            {
#if MONOMELON
                var onContractAcceptedField = typeof(S1Economy.Dealer).GetField("onContractAccepted", BindingFlags.Public | BindingFlags.Instance);
                if (onContractAcceptedField == null)
                    return;

                var existing = onContractAcceptedField.GetValue(Component) as Action;
                Action dispatch = DispatchContractAccepted;
                var combined = existing != null ? (Action)Delegate.Combine(existing, dispatch) : dispatch;
                onContractAcceptedField.SetValue(Component, combined);
#else
                var existing = Component.onContractAccepted;
                System.Action dispatch = global::S1API.Internal.Lifecycle.SceneReferences.Relay(DispatchContractAccepted);
                Component.onContractAccepted = existing != null
                    ? global::S1API.Internal.Lifecycle.SceneReferences.Relay(() =>
                    {
                        existing?.Invoke();
                        dispatch();
                    })
                    : dispatch;
#endif
                _contractAcceptedHooked = true;
            }
            catch (Exception ex)
            {
                Logger.Warning($"Exception wiring OnContractAccepted for {NPC.ID}: {ex.Message}");
            }
        }

        private void DispatchContractAccepted()
        {
            var handlers = _contractAcceptedHandlers;
            if (handlers == null)
                return;

            foreach (Action handler in handlers.GetInvocationList())
            {
                try { handler(); }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception in OnContractAccepted handler for {NPC.ID}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Subscribe to dealer recommended event.
        /// </summary>
        public event Action OnRecommended
        {
            add
            {
                EnsureDealer();
                if (Component == null || value == null) return;
                try
                {
                    var evt = GetRecommendedUnityEvent(true);
                    if (evt == null) return;
                    global::S1API.Utils.EventHelper.AddSceneListener(value, evt);
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception in OnRecommended for {NPC.ID}: {ex.Message}");
                }
            }
            remove
            {
                if (Component == null || value == null) return;
                try
                {
                    var evt = GetRecommendedUnityEvent(false);
                    if (evt == null) return;
                    global::S1API.Utils.EventHelper.RemoveListener(value, evt);
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Exception while removing OnRecommended handler for {NPC.ID}: {ex.Message}");
                }
            }
        }

        private UnityEvent? GetRecommendedUnityEvent(bool createIfMissing)
        {
            if (Component == null)
                return null;

#if MONOMELON
            var onRecommendedField = typeof(S1Economy.Dealer).GetField("onRecommended", BindingFlags.Public | BindingFlags.Instance);
            if (onRecommendedField == null)
                return null;
            var evt = onRecommendedField.GetValue(Component) as UnityEvent;
            if (evt == null && createIfMissing)
            {
                evt = new UnityEvent();
                onRecommendedField.SetValue(Component, evt);
            }
            return evt;
#else
            var onRecommendedProperty = typeof(S1Economy.Dealer).GetProperty("onRecommended", BindingFlags.Public | BindingFlags.Instance);
            if (onRecommendedProperty != null)
            {
                var evt = onRecommendedProperty.GetValue(Component) as UnityEvent;
                if (evt == null && createIfMissing)
                {
                    evt = new UnityEvent();
                    onRecommendedProperty.SetValue(Component, evt);
                }
                return evt;
            }

            var onRecommendedField = typeof(S1Economy.Dealer).GetField("onRecommended", BindingFlags.Public | BindingFlags.Instance);
            if (onRecommendedField == null)
                return null;

            var fieldEvent = onRecommendedField.GetValue(Component) as UnityEvent;
            if (fieldEvent == null && createIfMissing)
            {
                fieldEvent = new UnityEvent();
                onRecommendedField.SetValue(Component, fieldEvent);
            }

            return fieldEvent;
#endif
        }

        private static void SetNonPublicInstanceField(object target, string fieldName, object value)
        {
            if (target == null || string.IsNullOrEmpty(fieldName)) return;
            Internal.Utils.ReflectionUtils.TrySetFieldOrProperty(target, fieldName, value);
        }
    }
}
