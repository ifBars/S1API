#if IL2CPPMELON
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using S1AvatarFramework = Il2CppScheduleOne.AvatarFramework;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using S1Dialogue = Il2CppScheduleOne.Dialogue;
using S1Economy = Il2CppScheduleOne.Economy;
using S1Employees = Il2CppScheduleOne.Employees;
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1Messaging = Il2CppScheduleOne.Messaging;
using S1NPCFramework = Il2CppScheduleOne.NPCs.Framework;
using S1NPCs = Il2CppScheduleOne.NPCs;
using S1VoiceOver = Il2CppScheduleOne.VoiceOver;
using S1Localization = Il2CppScheduleOne.Core.Localization;
#elif MONOMELON
using S1AvatarFramework = ScheduleOne.AvatarFramework;
using S1DevUtilities = ScheduleOne.DevUtilities;
using S1Dialogue = ScheduleOne.Dialogue;
using S1Economy = ScheduleOne.Economy;
using S1Employees = ScheduleOne.Employees;
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1Messaging = ScheduleOne.Messaging;
using S1NPCFramework = ScheduleOne.NPCs.Framework;
using S1NPCs = ScheduleOne.NPCs;
using S1VoiceOver = ScheduleOne.VoiceOver;
using S1Localization = ScheduleOne.Core.Localization;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using S1API.Entities.Dealer;
using S1API.Entities.Supplier;
using S1API.Internal.Localization;
using S1API.Internal.Utils;
using UnityEngine;

namespace S1API.Internal.Entities
{
    internal static class NPCDataAccess
    {
        private static readonly Logging.Log Logger = new Logging.Log("NPCDataAccess");
#if !IL2CPPMELON
        private static readonly FieldInfo CurrentNpcDataField =
            typeof(S1NPCs.NPC).GetField("<NPCData>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(typeof(S1NPCs.NPC).FullName, "<NPCData>k__BackingField");
#endif

        // A pre-registration pass, the contract-load preparation and the pending spawn queue each touch every custom
        // NPC in one frame. The movement preset lookup scans all loaded objects, a set
        // each new clone adds to, and a scan that finds nothing has nothing to cache, so every NPC paid for full scans
        // that grew with the NPCs before it. Inside a lookup batch the first result, "none found" included, is reused
        // until the batch ends.
        private static int _lookupBatchDepth;
        private static bool _batchMovementResolved;
        private static S1NPCFramework.Movement? _batchMovement;

        internal static void BeginLookupBatch() => _lookupBatchDepth++;

        internal static void EndLookupBatch()
        {
            if (_lookupBatchDepth == 0 || --_lookupBatchDepth > 0)
                return;

            _batchMovementResolved = false;
            _batchMovement = null;
        }

        internal static void AssignNewData(
            S1NPCs.NPC npc,
            NpcRootRole rootRole,
            S1NPCs.NPC? sourceNpc = null)
        {
            if (npc == null)
                throw new ArgumentNullException(nameof(npc));

            S1NPCFramework.BaseNPCDataObject dataObject = rootRole switch
            {
                NpcRootRole.Dealer => ScriptableObject.CreateInstance<S1NPCFramework.DealerNPCDataObject>(),
                NpcRootRole.Supplier => ScriptableObject.CreateInstance<S1NPCFramework.SupplierNPCDataObject>(),
                _ => ScriptableObject.CreateInstance<S1NPCFramework.NPCDataObject>()
            };

            if (dataObject == null)
                throw new InvalidOperationException("Failed to create the beta NPC data object.");

            dataObject.hideFlags = HideFlags.DontUnloadUnusedAsset;
            dataObject.Initialize();
            S1NPCFramework.NPCData data = dataObject.GetOriginalData();
            PrepareData(data);
            if (rootRole == NpcRootRole.Supplier)
            {
                // Native supplier messaging presets do not allow their persistent
                // order conversations to be hidden from the Messages app.
                data.Messaging.ConversationCanBeHidden = false;
            }
            EnsureDialogueDatabase(data, sourceNpc);
            if (rootRole == NpcRootRole.Supplier)
                EnsureSupplierDialogueDatabase(data, required: false);
            SetDataObject(npc, dataObject);
            SetCurrentData(npc, data);
        }

        internal static void InitializeCurrentDataForConstruction(S1NPCs.NPC npc)
        {
            if (npc == null)
                throw new ArgumentNullException(nameof(npc));

            S1NPCFramework.BaseNPCDataObject dataObject = GetDataObject(npc)
                ?? throw new InvalidOperationException("The custom NPC prefab has no framework data object.");
            S1NPCFramework.NPCData data = dataObject.GetRuntimeData()
                ?? throw new InvalidOperationException("The custom NPC data object returned no runtime data.");
            PrepareData(data);
            SetCurrentData(npc, data);
        }

        internal static void PrepareForNativeAwake(S1NPCs.NPC npc)
        {
            // Construction reads NPCData while the object is inactive. Native Awake must
            // initialize it from the configured data object without deinitializing first.
            if (GetDataObject(npc) != null)
                SetCurrentData(npc, null!);
        }

        internal static bool ApplyIdentity(
            S1NPCs.NPC npc,
            string? id,
            string? firstName,
            string? lastName)
        {
            // Game 0.4.8 stores names as localized strings; plain-string names live in NpcNames.
            NpcNames.Set(npc,
                string.IsNullOrWhiteSpace(firstName) ? null : firstName,
                NpcNames.HasLastName(lastName ?? string.Empty) ? lastName : string.Empty);
            return ApplyToData(npc, data =>
            {
                if (!string.IsNullOrWhiteSpace(id))
                    data.BasicInfo.ID = id;
            });
        }

        internal static string GetId(S1NPCs.NPC npc) =>
            GetCurrentData(npc)?.BasicInfo?.ID ?? string.Empty;

        internal static string GetFirstName(S1NPCs.NPC npc) => NpcNames.GetFirstName(npc);

        internal static string GetLastName(S1NPCs.NPC npc) => NpcNames.GetLastName(npc);

        internal static bool ApplyFirstName(S1NPCs.NPC npc, string firstName)
        {
            if (npc == null)
                return false;
            NpcNames.Set(npc, firstName ?? string.Empty, null);
            return true;
        }

        internal static bool ApplyLastName(S1NPCs.NPC npc, string lastName)
        {
            if (npc == null)
                return false;
            NpcNames.Set(npc, null, NpcNames.HasLastName(lastName ?? string.Empty) ? lastName : string.Empty);
            return true;
        }

        internal static bool ApplyId(S1NPCs.NPC npc, string id) =>
            ApplyToData(npc, data => data.BasicInfo.ID = id ?? string.Empty);

        internal static bool ApplyIcon(S1NPCs.NPC npc, Sprite? icon)
        {
            return ApplyToData(npc, data => data.Appearance.Mugshot = icon);
        }

        internal static bool ApplyDefaultRelationshipValue(S1NPCs.NPC npc, float value)
        {
            return ApplyToData(npc, data =>
            {
                if (data.Relationship == null)
                    throw new InvalidOperationException("The custom NPC data has no relationship settings.");

                data.Relationship.DefaultRelationshipValue = value;
            });
        }

        internal static Sprite? GetIcon(S1NPCs.NPC npc) =>
            GetCurrentData(npc)?.Appearance?.Mugshot;

        internal static bool ApplyVoice(
            S1NPCs.NPC npc,
            S1VoiceOver.VODatabase database,
            float? pitch)
        {
            if (database == null)
                throw new ArgumentNullException(nameof(database));

            return ApplyToData(npc, data =>
            {
                if (data.Voice == null)
                    throw new InvalidOperationException("The custom NPC data has no voice settings.");

                data.Voice.VoiceDatabase = database;
                if (pitch.HasValue)
                    data.Voice.VoicePitch = pitch.Value;
            });
        }

        internal static bool GetConversationCanBeHidden(S1NPCs.NPC npc) =>
            GetCurrentData(npc)?.Messaging?.ConversationCanBeHidden ?? false;

        internal static bool ApplyConversationCanBeHidden(S1NPCs.NPC npc, bool value) =>
            ApplyToData(npc, data => data.Messaging.ConversationCanBeHidden = value);

        internal static IReadOnlyList<S1Messaging.EConversationCategory> GetConversationCategories(
            S1NPCs.NPC npc)
        {
            var categories = GetCurrentData(npc)?.Messaging?.ConversationCategories;
            if (categories == null)
                return Array.Empty<S1Messaging.EConversationCategory>();

            var result = new List<S1Messaging.EConversationCategory>(categories.Length);
            foreach (S1Messaging.EConversationCategory category in categories)
                result.Add(category);
            return result;
        }

        internal static bool ApplyConversationCategories(
            S1NPCs.NPC npc,
            IEnumerable<S1Messaging.EConversationCategory> categories)
        {
            var values = categories?.ToArray() ?? Array.Empty<S1Messaging.EConversationCategory>();
            return ApplyToData(npc, data =>
            {
#if IL2CPPMELON
                var array = new Il2CppStructArray<S1Messaging.EConversationCategory>(values.Length);
                for (int i = 0; i < values.Length; i++)
                    array[i] = values[i];
                data.Messaging.ConversationCategories = array;
#else
                data.Messaging.ConversationCategories = values;
#endif
            });
        }

        internal static bool ApplyAppearance(S1NPCs.NPC npc, S1AvatarFramework.AvatarSettings? settings)
        {
            if (settings == null)
                return false;

            S1NPCFramework.Appearance? appearance = GetOriginalData(npc)?.Appearance;
            if (appearance == null)
                return false;

            appearance.DefaultAppearance = settings.EquivalentNakedAppearance;
            appearance.DefaultOutfit = settings.EquivalentOutfit;
            return true;
        }

        internal static bool ApplyDealerDefaults(
            S1Economy.Dealer dealer,
            DealerDataBuilder.DealerConfigData data)
        {
            if (dealer == null || data == null)
                return false;

            S1NPCFramework.NPCData? originalData = GetOriginalData(dealer);
            if (originalData == null
                || !CrossType.Is(originalData, out S1NPCFramework.DealerNPCData dealerData))
                return false;

            ApplyDealerDefaults(dealerData, data);

            S1NPCFramework.NPCData? currentData = GetCurrentData(dealer);
            if (currentData != null
                && CrossType.Is(currentData, out S1NPCFramework.DealerNPCData currentDealerData)
                && !ReferenceEquals(currentDealerData, dealerData))
            {
                ApplyDealerDefaults(currentDealerData, data);
            }

            return true;
        }

        internal static bool ApplySupplierDefaults(
            S1Economy.Supplier supplier,
            SupplierDataBuilder.SupplierConfigData data)
        {
            if (supplier == null || data == null)
                return false;

            S1NPCFramework.NPCData? originalData = GetOriginalData(supplier);
            if (originalData == null
                || !CrossType.Is(originalData, out S1NPCFramework.SupplierNPCData supplierData))
                return false;

            ApplySupplierDefaults(supplierData, data);

            S1NPCFramework.NPCData? currentData = GetCurrentData(supplier);
            if (currentData != null
                && CrossType.Is(currentData, out S1NPCFramework.SupplierNPCData currentSupplierData)
                && !ReferenceEquals(currentSupplierData, supplierData))
            {
                ApplySupplierDefaults(currentSupplierData, data);
            }

            return true;
        }

        internal static void PrepareForRuntime(S1NPCs.NPC npc)
        {
            S1NPCFramework.NPCData data = GetOriginalData(npc)
                ?? throw new InvalidOperationException("The beta NPC has no framework data before network spawn.");

            PrepareData(data);
            EnsureDialogueDatabase(data);

            if (CrossType.Is(data, out S1NPCFramework.SupplierNPCData _))
                EnsureSupplierDialogueDatabase(data, required: true);

            if (CrossType.Is(data, out S1NPCFramework.DealerNPCData _))
                EnsureDealerDialogueDefaults(npc, logFailure: false);
        }

        private static void ApplyDealerDefaults(
            S1NPCFramework.DealerNPCData dealerData,
            DealerDataBuilder.DealerConfigData data)
        {
            dealerData.SigningFee = data.SigningFee;
            dealerData.SalesCutPercentage = data.Cut;
            dealerData.DealerType = (S1Economy.EDealerType)(int)data.DealerType;
            // Game 0.4.8 removed DealerNPCData.HomeName; S1API resolves the home building itself (NPCPrefabIdentity).
        }

#if MONOMELON
        private static readonly HarmonyLib.AccessTools.FieldRef<S1NPCFramework.SupplierNPCData, S1Localization.LocalizableString> SupplierUnlockHintField =
            HarmonyLib.AccessTools.FieldRefAccess<S1NPCFramework.SupplierNPCData, S1Localization.LocalizableString>("_unlockHint");
#endif

        private static void SetSupplierUnlockHint(S1NPCFramework.SupplierNPCData supplierData, string hint)
        {
#if IL2CPPMELON
            supplierData._unlockHint = LocalizableStrings.SetPlainText(supplierData._unlockHint, hint);
#else
            SupplierUnlockHintField(supplierData) = LocalizableStrings.SetPlainText(SupplierUnlockHintField(supplierData), hint);
#endif
        }

        internal static string ConvertLegacyHintPlaceholders(string? hint) =>
            (hint ?? string.Empty).Replace("<NAME>", "{Name}").Replace("<PRODUCT>", "{DrugType}");

        private static void ApplySupplierDefaults(
            S1NPCFramework.SupplierNPCData supplierData,
            SupplierDataBuilder.SupplierConfigData data)
        {
            supplierData.MinimumDeaddropOrderLimit = data.MinimumDeaddropOrderLimit;
            supplierData.MaximumDeaddropOrderLimit = data.MaximumDeaddropOrderLimit;
            // Game 0.4.8: the unlock hint is a LocalizableString read by Supplier.GetUnlockHint; the recommendation
            // message has no native successor (customers speak their own dialogue line).
            SetSupplierUnlockHint(supplierData, ConvertLegacyHintPlaceholders(data.SupplierUnlockHint));

#if IL2CPPMELON
            IReadOnlyList<S1ItemFramework.StorableItemDefinition> deliveryItems =
                data.ResolveDeliveryItems();
            var listings = new Il2CppReferenceArray<Il2CppScheduleOne.UI.Phone.PhoneShopInterface.Listing>(deliveryItems.Count);
            for (int i = 0; i < deliveryItems.Count; i++)
                listings[i] = new Il2CppScheduleOne.UI.Phone.PhoneShopInterface.Listing(deliveryItems[i]);
#else
            IReadOnlyList<S1ItemFramework.StorableItemDefinition> deliveryItems =
                data.ResolveDeliveryItems();
            var listings = new ScheduleOne.UI.Phone.PhoneShopInterface.Listing[deliveryItems.Count];
            for (int i = 0; i < deliveryItems.Count; i++)
                listings[i] = new ScheduleOne.UI.Phone.PhoneShopInterface.Listing(deliveryItems[i]);
#endif
            supplierData.DeliveryShopListings = listings;
        }

        private static S1NPCFramework.NPCData? GetOriginalData(S1NPCs.NPC? npc)
        {
            return npc == null ? null : GetDataObject(npc)?.GetOriginalData();
        }

        private static S1NPCFramework.NPCData? GetCurrentData(S1NPCs.NPC? npc)
        {
            if (npc == null)
                return null;

            return npc.NPCData ?? GetOriginalData(npc);
        }

        private static bool ApplyToData(S1NPCs.NPC? npc, Action<S1NPCFramework.NPCData> apply)
        {
            if (npc == null)
                return false;

            S1NPCFramework.NPCData? originalData = GetOriginalData(npc);
            S1NPCFramework.NPCData? currentData = npc.NPCData;
            if (originalData == null && currentData == null)
                return false;

            if (originalData != null)
                apply(originalData);
            if (currentData != null && !ReferenceEquals(currentData, originalData))
                apply(currentData);
            return true;
        }

        internal static S1NPCFramework.BaseNPCDataObject? GetDataObject(S1NPCs.NPC npc)
        {
            return ReflectionUtils.TryGetFieldOrProperty(
                npc,
                "_defaultNPCData") as S1NPCFramework.BaseNPCDataObject;
        }

        private static void SetDataObject(
            S1NPCs.NPC npc,
            S1NPCFramework.BaseNPCDataObject dataObject)
        {
            ReflectionUtils.TrySetFieldOrProperty(npc, "_defaultNPCData", dataObject);
        }

        private static void SetCurrentData(S1NPCs.NPC npc, S1NPCFramework.NPCData data)
        {
#if IL2CPPMELON
            npc.NPCData = data;
#else
            CurrentNpcDataField.SetValue(npc, data);
#endif
        }

        private static void PrepareData(S1NPCFramework.NPCData data)
        {
            if (data == null)
                throw new InvalidOperationException("The beta NPC data object returned no data.");

#if IL2CPPMELON
            data.Inventory.RandomInventoryItems ??=
                new Il2CppReferenceArray<S1NPCFramework.Inventory.WeightedItem>(0);
            data.Inventory.StartingInventoryItems ??=
                new Il2CppReferenceArray<S1ItemFramework.ItemDefinition>(0);
            data.Messaging.ConversationCategories ??=
                new Il2CppStructArray<S1Messaging.EConversationCategory>(0);

            if (CrossType.Is(data, out S1NPCFramework.SupplierNPCData supplierData))
                supplierData.DeliveryShopListings ??=
                    new Il2CppReferenceArray<Il2CppScheduleOne.UI.Phone.PhoneShopInterface.Listing>(0);
#else
            data.Inventory.RandomInventoryItems ??= Array.Empty<S1NPCFramework.Inventory.WeightedItem>();
            data.Inventory.StartingInventoryItems ??= Array.Empty<ScheduleOne.ItemFramework.ItemDefinition>();
            data.Messaging.ConversationCategories ??= Array.Empty<ScheduleOne.Messaging.EConversationCategory>();

            if (CrossType.Is(data, out S1NPCFramework.SupplierNPCData supplierData))
                supplierData.DeliveryShopListings ??= Array.Empty<ScheduleOne.UI.Phone.PhoneShopInterface.Listing>();
#endif

            EnsureMovementDefaults(data);
        }

        private static readonly SceneObjectIndex<S1NPCFramework.MovementPreset> MovementPresets =
            new SceneObjectIndex<S1NPCFramework.MovementPreset>(
                () => Resources.FindObjectsOfTypeAll<S1NPCFramework.MovementPreset>(),
                _ => null,
                preset => preset != null);

        /// <summary>
        /// A freshly created NPCDataObject has no MovementPreset assigned, so
        /// NPCData.Movement falls back to the hardcoded class default (WalkSpeed 1.8),
        /// which is noticeably faster than every vanilla NPC archetype - they're all tuned
        /// to a slower shared preset (observed: WalkSpeed 1.2). Source the real value from
        /// any loaded preset so custom NPCs match vanilla walking pace.
        /// </summary>
        private static void EnsureMovementDefaults(S1NPCFramework.NPCData data)
        {
            S1NPCFramework.Movement movement = data.Movement;
            if (movement == null)
                return;

            S1NPCFramework.Movement? donor;
            if (_lookupBatchDepth > 0 && _batchMovementResolved)
            {
                donor = _batchMovement;
            }
            else
            {
                donor = FirstMovementValue();
                if (donor == null)
                {
                    // A preset may have loaded or initialised since the presets were indexed.
                    MovementPresets.Invalidate();
                    donor = FirstMovementValue();
                }

                if (_lookupBatchDepth > 0)
                {
                    _batchMovement = donor;
                    _batchMovementResolved = true;
                }
            }

            movement.WalkSpeed = donor?.WalkSpeed ?? 1.2f;
            movement.MaxSpeed = donor?.MaxSpeed ?? movement.MaxSpeed;
        }

        private static S1NPCFramework.Movement? FirstMovementValue() =>
            MovementPresets.All()
                .Select(preset => preset?.GetValue())
                .FirstOrDefault(value => value != null);

        // Game 0.4.8 replaced dialogue databases with string tables. NPCData.Dialogue names a common table (a preset
        // or a custom table) plus additional tables, and DialogueHandler.Initialize builds the NPC's lines from them
        // with the shared role dialogue (DialogueManager.FallbackDialogue, one table per archetype) chained underneath.
        // A fresh data object already selects a valid preset, so only a source NPC's settings need carrying over.
        private static void EnsureDialogueDatabase(
            S1NPCFramework.NPCData data,
            S1NPCs.NPC? sourceNpc = null)
        {
            if (data.Dialogue == null)
                throw new InvalidOperationException("The beta NPC data has no dialogue settings.");

            if (sourceNpc == null)
                return;

            S1NPCFramework.NPCData? sourceData = GetOriginalData(sourceNpc) ?? GetCurrentData(sourceNpc);
            bool sourceIsEmployee = sourceNpc is S1Employees.Employee;
            if (ShouldReuseSourceDialogueDatabase(sourceIsEmployee)
                && sourceData?.Dialogue != null)
            {
                // NPCData.Dialogue is get-only (it may resolve a shared preset), so copy the settings into the fresh
                // data's own value instead of replacing it.
                S1NPCFramework.Dialogue copy = sourceData.Dialogue.GetCopy();
                S1NPCFramework.Dialogue target = data.Dialogue;
                target.CommonDialogueMode = copy.CommonDialogueMode;
                target.PresetCommonDialogue = copy.PresetCommonDialogue;
                target.CustomCommonDialogueTable = copy.CustomCommonDialogueTable;
                target.AdditionalDialogueTables = copy.AdditionalDialogueTables;
            }

            if (sourceIsEmployee)
            {
                Logger.Debug(
                    "[S1API][BaseEmployeeFallback][Dialogue] Kept the default common dialogue preset instead of the " +
                    "employee source's dialogue tables for the replacement NPC data.");
            }
        }

        /// <summary>
        /// Determines whether a source NPC's dialogue settings may be inherited by a rebuilt custom NPC.
        /// Employee dialogue contains employee-only greeting and transfer content, so the BaseEmployee
        /// fallback must instead keep the native default common dialogue for the replacement NPC role.
        /// </summary>
        internal static bool ShouldReuseSourceDialogueDatabase(bool sourceIsEmployee) => !sourceIsEmployee;

        // Before 0.4.8 a custom supplier needed a cloned dialogue database holding the supplier entries. Since 0.4.8
        // the native supplier reads Supplier/* keys, and every handler falls back to DialogueManager.FallbackDialogue,
        // which is built from one table per archetype (Supplier included). Custom suppliers therefore resolve the
        // native supplier lines without S1API changes; this only checks the settings and reports a missing fallback.
        private static readonly string[] SupplierDialogueKeys =
        {
            "Supplier/unlocked",
            "Supplier/dead_drop_requested",
            "Supplier/dead_drop_ready",
            "Supplier/request_repayment",
            "Supplier/meetings_unlocked",
            "Supplier/agree_to_meeting",
            "Supplier/meeting_greeting",
            "Supplier/deliveries_unlocked",
            "Supplier/repayment_explanation",
            "Supplier/received_repayment",
            "Supplier/debt_cleared",
            "Supplier/debt_reduced"
        };

        private static bool _supplierFallbackChecked;

        private static void EnsureSupplierDialogueDatabase(
            S1NPCFramework.NPCData data,
            bool required)
        {
            if (data.Dialogue == null)
            {
                if (required)
                    throw new InvalidOperationException("The beta supplier NPC data has no dialogue settings.");

                return;
            }

            if (_supplierFallbackChecked || !S1DevUtilities.Singleton<S1Dialogue.DialogueManager>.InstanceExists)
                return;

            S1Dialogue.RuntimeDialogueCollection? fallback =
                S1DevUtilities.Singleton<S1Dialogue.DialogueManager>.Instance.FallbackDialogue;
            if (fallback == null)
                return;

            _supplierFallbackChecked = true;
            var missing = SupplierDialogueKeys.Where(key => !fallback.DoesDialogueKeyExist(key)).ToList();
            if (missing.Count > 0)
            {
                Logger.Warning(
                    "The native fallback dialogue has no line for supplier key(s) " +
                    $"{string.Join(", ", missing)}. Custom suppliers show empty text for them unless a mod sets them " +
                    "with NPCDialogue.SetDialogueLines.");
            }
        }

        internal static bool EnsureDealerDialogueDefaults(S1NPCs.NPC npc, bool logFailure = true)
        {
            if (npc == null)
                return false;

            var targets = new List<S1NPCFramework.DealerNPCData>();
            AddDealerDataTarget(targets, GetOriginalData(npc));
            AddDealerDataTarget(targets, GetCurrentData(npc));
            if (CrossType.Is(npc, out S1Economy.Dealer dealer)
                && dealer.DealerData != null)
                targets.Add(dealer.DealerData);

            bool ready = targets.Count > 0;
            foreach (S1NPCFramework.DealerNPCData target in targets)
                ready &= PopulateDealerDialogueDefaults(target);

            if (ready && dealer != null)
                LinkDealerRecruitConversation(dealer);

            if (!ready && logFailure)
            {
                Logger.Error(
                    $"Dealer '{GetId(npc)}' has no complete native dealer dialogue template. " +
                    "Recruitment, cash collection, or customer assignment dialogue may be unavailable.");
            }

            return ready;
        }

        /// <summary>
        /// Points the private <c>_recruitConversation</c> of the dealer's controller at
        /// <c>DealerData.RecruitDialogue</c>. Vanilla fills &lt;SIGNING_FEE&gt;/&lt;CUT&gt;, charges the fee
        /// and recruits only while the active dialogue is that conversation. On a vanilla dealer the
        /// serialized field already references the same asset; a controller added at runtime has it null.
        /// </summary>
        private static void LinkDealerRecruitConversation(S1Economy.Dealer dealer)
        {
            string id = GetId(dealer);
            S1Dialogue.DialogueController_Dealer? controller = dealer.DialogueController;
            if (controller == null)
                controller = dealer.GetComponentInChildren<S1Dialogue.DialogueController_Dealer>(true);
            if (controller == null)
            {
                Logger.Warning($"[S1API][DealerDialogue] '{id}': no dealer dialogue controller; recruit dialogue placeholders will not be filled.");
                return;
            }

            S1Dialogue.Conversation? recruit = dealer.DealerData?.RecruitDialogue;
            if (recruit == null)
            {
                Logger.Warning($"[S1API][DealerDialogue] '{id}': dealer data has no recruit dialogue; recruit dialogue placeholders will not be filled.");
                return;
            }

            object? current = ReflectionUtils.TryGetFieldOrProperty(controller, "_recruitConversation");
            if (current is UnityEngine.Object currentObject && currentObject == (UnityEngine.Object)recruit)
                return;

            if (!ReflectionUtils.TrySetFieldOrProperty(controller, "_recruitConversation", recruit))
            {
                Logger.Error($"[S1API][DealerDialogue] '{id}': could not set _recruitConversation on DialogueController_Dealer; the recruit dialogue will show raw placeholders and cannot recruit.");
                return;
            }

            Logger.Debug($"[S1API][DealerDialogue] '{id}': linked the recruit conversation to the dealer controller.");
        }

        private static void AddDealerDataTarget(
            ICollection<S1NPCFramework.DealerNPCData> targets,
            S1NPCFramework.NPCData? data)
        {
            if (data != null
                && CrossType.Is(data, out S1NPCFramework.DealerNPCData dealerData))
            {
                targets.Add(dealerData);
            }
        }

        internal static bool HasCompleteDealerDialogueSet(
            bool hasRecruitDialogue,
            bool hasCollectCashDialogue,
            bool hasAssignCustomersDialogue) =>
            hasRecruitDialogue && hasCollectCashDialogue && hasAssignCustomersDialogue;

        // Despite the dealer context, this is the stable name of the vanilla recruitment asset.
        internal const string DealerRecruitDialogueName = "Supplier_Recruitment";
        internal const string DealerCollectCashDialogueName = "Dealer_CollectCash";
        internal const string DealerAssignCustomersDialogueName = "Dealer_AssignCustomers";

        private static S1Dialogue.Conversation? _fallbackRecruitDialogue;
        private static S1Dialogue.Conversation? _fallbackCollectCashDialogue;
        private static S1Dialogue.Conversation? _fallbackAssignCustomersDialogue;
        private static S1Dialogue.Conversation? _cachedRecruitDialogue;
        private static S1Dialogue.Conversation? _cachedCollectCashDialogue;
        private static S1Dialogue.Conversation? _cachedAssignCustomersDialogue;

        private static bool PopulateDealerDialogueDefaults(S1NPCFramework.DealerNPCData dealerData)
        {
            if (HasCompleteDealerDialogueSet(
                    dealerData.RecruitDialogue != null,
                    dealerData.CollectCashDialogue != null,
                    dealerData.AssignCustomersDialogue != null))
            {
                CacheDealerDialogueDefaults(dealerData);
                return true;
            }

            if (TryCopyCachedDealerDialogueDefaults(dealerData))
                return true;

            // DealerNPCDataObject assets are no longer reliably enumerated in 0.4.6, but the
            // loaded native Dealer components still expose their complete current/original data.
            foreach (S1Economy.Dealer donorDealer in
                     Resources.FindObjectsOfTypeAll<S1Economy.Dealer>())
            {
                if (donorDealer == null)
                    continue;

                S1NPCFramework.DealerNPCData? source = donorDealer.DealerData;
                if (source == null)
                    TryGetDealerData(GetOriginalData(donorDealer), out source);
                if (!TryCopyDealerDialogueDefaults(dealerData, source))
                    continue;

                CacheDealerDialogueDefaults(source!);
                return true;
            }

            S1NPCFramework.DealerNPCDataObject[] donors =
                Resources.FindObjectsOfTypeAll<S1NPCFramework.DealerNPCDataObject>();
            foreach (S1NPCFramework.DealerNPCDataObject donor in donors)
            {
                if (donor == null)
                    continue;

                TryGetDealerData(donor.GetOriginalData(), out S1NPCFramework.DealerNPCData? source);
                if (source == null)
                    TryGetDealerData(donor.GetRuntimeData(), out source);
                if (!TryCopyDealerDialogueDefaults(dealerData, source))
                    continue;

                CacheDealerDialogueDefaults(source!);
                return true;
            }

            // 0.4.6 no longer guarantees that native DealerNPCDataObject assets are surfaced by
            // FindObjectsOfTypeAll. Their referenced DialogueContainer assets are still loaded for
            // base-game dealers, so resolve the same three vanilla assets by stable asset name.
            S1Dialogue.Conversation[] dialogues =
                Resources.FindObjectsOfTypeAll<S1Dialogue.Conversation>();
            if (dealerData.RecruitDialogue == null)
                dealerData.RecruitDialogue =
                    FindDialogueContainer(dialogues, DealerRecruitDialogueName);
            if (dealerData.CollectCashDialogue == null)
                dealerData.CollectCashDialogue =
                    FindDialogueContainer(dialogues, DealerCollectCashDialogueName);
            if (dealerData.AssignCustomersDialogue == null)
                dealerData.AssignCustomersDialogue =
                    FindDialogueContainer(dialogues, DealerAssignCustomersDialogueName);

            // On 0.4.6 the three containers can be absent from Unity's loaded-object set until a
            // native dealer has already initialized. Custom NPCs spawn earlier than that in some
            // saves, so preserve the native dialogue graph as an always-available final fallback.
            if (dealerData.RecruitDialogue == null)
                dealerData.RecruitDialogue = GetFallbackRecruitDialogue();
            if (dealerData.CollectCashDialogue == null)
                dealerData.CollectCashDialogue = GetFallbackCollectCashDialogue();
            if (dealerData.AssignCustomersDialogue == null)
                dealerData.AssignCustomersDialogue = GetFallbackAssignCustomersDialogue();

            bool ready = HasCompleteDealerDialogueSet(
                dealerData.RecruitDialogue != null,
                dealerData.CollectCashDialogue != null,
                dealerData.AssignCustomersDialogue != null);
            if (!ready)
            {
                Logger.Error(
                    "[S1API][DealerDialogue] Failed to persist fallback containers on DealerNPCData. " +
                    $"RecruitManagedNull={ReferenceEquals(dealerData.RecruitDialogue, null)}, " +
                    $"CollectManagedNull={ReferenceEquals(dealerData.CollectCashDialogue, null)}, " +
                    $"AssignManagedNull={ReferenceEquals(dealerData.AssignCustomersDialogue, null)}, " +
                    $"FallbackRecruitManagedNull={ReferenceEquals(_fallbackRecruitDialogue, null)}, " +
                    $"FallbackCollectManagedNull={ReferenceEquals(_fallbackCollectCashDialogue, null)}, " +
                    $"FallbackAssignManagedNull={ReferenceEquals(_fallbackAssignCustomersDialogue, null)}.");
            }
            else
            {
                CacheDealerDialogueDefaults(dealerData);
            }

            return ready;
        }

        private static bool TryCopyCachedDealerDialogueDefaults(
            S1NPCFramework.DealerNPCData target)
        {
            if (!HasCompleteDealerDialogueSet(
                    _cachedRecruitDialogue != null,
                    _cachedCollectCashDialogue != null,
                    _cachedAssignCustomersDialogue != null))
            {
                return false;
            }

            if (target.RecruitDialogue == null)
                target.RecruitDialogue = _cachedRecruitDialogue;
            if (target.CollectCashDialogue == null)
                target.CollectCashDialogue = _cachedCollectCashDialogue;
            if (target.AssignCustomersDialogue == null)
                target.AssignCustomersDialogue = _cachedAssignCustomersDialogue;

            return HasCompleteDealerDialogueSet(
                target.RecruitDialogue != null,
                target.CollectCashDialogue != null,
                target.AssignCustomersDialogue != null);
        }

        private static void CacheDealerDialogueDefaults(
            S1NPCFramework.DealerNPCData source)
        {
            if (!HasCompleteDealerDialogueSet(
                    source.RecruitDialogue != null,
                    source.CollectCashDialogue != null,
                    source.AssignCustomersDialogue != null))
            {
                return;
            }

            _cachedRecruitDialogue = source.RecruitDialogue;
            _cachedCollectCashDialogue = source.CollectCashDialogue;
            _cachedAssignCustomersDialogue = source.AssignCustomersDialogue;
        }

        private static bool TryGetDealerData(
            S1NPCFramework.NPCData? data,
            out S1NPCFramework.DealerNPCData? dealerData)
        {
            if (data != null
                && CrossType.Is(data, out S1NPCFramework.DealerNPCData typedData))
            {
                dealerData = typedData;
                return true;
            }

            dealerData = null;
            return false;
        }

        private static bool TryCopyDealerDialogueDefaults(
            S1NPCFramework.DealerNPCData target,
            S1NPCFramework.DealerNPCData? source)
        {
            if (source == null
                || !HasCompleteDealerDialogueSet(
                    source.RecruitDialogue != null,
                    source.CollectCashDialogue != null,
                    source.AssignCustomersDialogue != null))
            {
                return false;
            }

            if (target.RecruitDialogue == null)
                target.RecruitDialogue = source.RecruitDialogue;
            if (target.CollectCashDialogue == null)
                target.CollectCashDialogue = source.CollectCashDialogue;
            if (target.AssignCustomersDialogue == null)
                target.AssignCustomersDialogue = source.AssignCustomersDialogue;
            return HasCompleteDealerDialogueSet(
                target.RecruitDialogue != null,
                target.CollectCashDialogue != null,
                target.AssignCustomersDialogue != null);
        }

        private static S1Dialogue.Conversation? FindDialogueContainer(
            IEnumerable<S1Dialogue.Conversation> dialogues,
            string name) =>
            dialogues.FirstOrDefault(dialogue =>
                dialogue != null
                && string.Equals(dialogue.name, name, StringComparison.Ordinal));

        private static S1Dialogue.Conversation GetFallbackRecruitDialogue()
        {
            if (_fallbackRecruitDialogue != null)
                return _fallbackRecruitDialogue;

            const string entryGuid = "e53bd440-29c4-4dce-a5cd-7415dcda83f8";
            const string confirmGuid = "4854545e-b2f9-4cba-9703-94e68c058352";
            const string exitGuid = "1575094b-13a3-4d54-9c06-136b571f8c51";
            const string acceptedGuid = "dbffb23a-034f-4d0f-9815-36cc247335b6";

            S1Dialogue.Conversation dialogue = CreateDialogueContainer(
                DealerRecruitDialogueName);
            AddDialogueNode(
                dialogue,
                CreateDialogueNode(
                    entryGuid,
                    "Alright, I'll be a dealer for you but there is a <SIGNING_FEE> signing fee, " +
                    "and I'll take a <CUT> cut of each sale. We got a deal?",
                    "ENTRY",
                    new Vector2(416f, 458f),
                    CreateDialogueChoices(
                        CreateDialogueChoice(confirmGuid, "Deal (<SIGNING_FEE>)", "CONFIRM"),
                        CreateDialogueChoice(exitGuid, "Nevermind", string.Empty))));
            AddDialogueNode(
                dialogue,
                CreateDialogueNode(
                    acceptedGuid,
                    "Thank you. Bring me some product and assign some customers to me, and I'll get to work.",
                    string.Empty,
                    new Vector2(1313f, 566f),
                    CreateDialogueChoices()));
            AddNodeLink(dialogue, entryGuid, confirmGuid, acceptedGuid);

            _fallbackRecruitDialogue = dialogue;
            return dialogue;
        }

        private static S1Dialogue.Conversation GetFallbackCollectCashDialogue()
        {
            if (_fallbackCollectCashDialogue != null)
                return _fallbackCollectCashDialogue;

            S1Dialogue.Conversation dialogue = CreateDialogueContainer(
                DealerCollectCashDialogueName);
            AddDialogueNode(
                dialogue,
                CreateDialogueNode(
                    "4057413b-2c8a-411d-a9a0-d8e606558846",
                    "No worries, here you are.",
                    "ENTRY",
                    new Vector2(765f, 412f),
                    CreateDialogueChoices()));

            _fallbackCollectCashDialogue = dialogue;
            return dialogue;
        }

        private static S1Dialogue.Conversation GetFallbackAssignCustomersDialogue()
        {
            if (_fallbackAssignCustomersDialogue != null)
                return _fallbackAssignCustomersDialogue;

            S1Dialogue.Conversation dialogue = CreateDialogueContainer(
                DealerAssignCustomersDialogueName);
            AddDialogueNode(
                dialogue,
                CreateDialogueNode(
                    "56a2eae5-0e64-4ca1-b296-148df22793f9",
                    "You can assign customers to me with the dealer management app on your phone.",
                    "ENTRY",
                    new Vector2(622f, 287f),
                    CreateDialogueChoices()));

            _fallbackAssignCustomersDialogue = dialogue;
            return dialogue;
        }

        private static S1Dialogue.Conversation CreateDialogueContainer(string name)
        {
            S1Dialogue.Conversation dialogue =
                ScriptableObject.CreateInstance<S1Dialogue.Conversation>();
            if (dialogue == null)
                throw new InvalidOperationException($"Failed to create dealer dialogue '{name}'.");

            dialogue.name = name;
            dialogue.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return dialogue;
        }

        private static S1Dialogue.DialogueNodeData CreateDialogueNode(
            string guid,
            string text,
            string label,
            Vector2 position,
#if IL2CPPMELON
            Il2CppReferenceArray<S1Dialogue.DialogueChoiceData> choices)
#else
            S1Dialogue.DialogueChoiceData[] choices)
#endif
        {
            return new S1Dialogue.DialogueNodeData
            {
                Guid = guid,
                DialogueText = text,
                DialogueNodeLabel = label,
                Position = position,
                choices = choices,
                VoiceLine = S1VoiceOver.EVOLineType.None
            };
        }

        private static S1Dialogue.DialogueChoiceData CreateDialogueChoice(
            string guid,
            string text,
            string label) =>
            new S1Dialogue.DialogueChoiceData
            {
                Guid = guid,
                ChoiceText = text,
                ChoiceLabel = label,
                ShowWorldspaceDialogue = true
            };

#if IL2CPPMELON
        private static Il2CppReferenceArray<S1Dialogue.DialogueChoiceData> CreateDialogueChoices(
            params S1Dialogue.DialogueChoiceData[] choices)
        {
            var result = new Il2CppReferenceArray<S1Dialogue.DialogueChoiceData>(choices.Length);
            for (int i = 0; i < choices.Length; i++)
                result[i] = choices[i];
            return result;
        }
#else
        private static S1Dialogue.DialogueChoiceData[] CreateDialogueChoices(
            params S1Dialogue.DialogueChoiceData[] choices) => choices;
#endif

        private static void AddDialogueNode(
            S1Dialogue.Conversation dialogue,
            S1Dialogue.DialogueNodeData node)
        {
            if (dialogue.DialogueNodeData == null)
            {
#if IL2CPPMELON
                dialogue.DialogueNodeData =
                    new Il2CppSystem.Collections.Generic.List<S1Dialogue.DialogueNodeData>();
#else
                dialogue.DialogueNodeData = new List<S1Dialogue.DialogueNodeData>();
#endif
            }

            dialogue.DialogueNodeData.Add(node);
        }

        private static void AddNodeLink(
            S1Dialogue.Conversation dialogue,
            string baseNodeGuid,
            string baseChoiceGuid,
            string targetNodeGuid)
        {
            if (dialogue.NodeLinks == null)
            {
#if IL2CPPMELON
                dialogue.NodeLinks =
                    new Il2CppSystem.Collections.Generic.List<S1Dialogue.NodeLinkData>();
#else
                dialogue.NodeLinks = new List<S1Dialogue.NodeLinkData>();
#endif
            }

            dialogue.NodeLinks.Add(
                new S1Dialogue.NodeLinkData
                {
                    BaseDialogueOrBranchNodeGuid = baseNodeGuid,
                    BaseChoiceOrOptionGUID = baseChoiceGuid,
                    TargetNodeGuid = targetNodeGuid
                });
        }
    }
}
