using S1API.GameAccess;
#if (IL2CPPMELON)
using Il2CppScheduleOne.Product;
using S1MethDefinition = Il2CppScheduleOne.Product.MethDefinition;
using S1Properties = Il2CppScheduleOne.Effects;
#elif MONOMELON
using ScheduleOne.Product;
using S1MethDefinition = ScheduleOne.Product.MethDefinition;
using S1Properties = ScheduleOne.Effects;
#endif

using System.Collections.Generic;
using S1API.Internal.Utils;
using S1API.Items;
using S1API.Properties;
using S1API.Properties.Interfaces;

namespace S1API.Products
{
    /// <summary>
    /// Represents the definition of a meth product within the ScheduleOne product framework.
    /// </summary>
    public class MethDefinition : ProductDefinition
    {
        /// <summary>
        /// INTERNAL: Strongly typed access to S1MethDefinition.
        /// </summary>
        internal S1MethDefinition S1MethDefinition =>
            CrossType.As<S1MethDefinition>(S1ItemDefinition);

        /// <summary>
        /// Gets the game's meth definition that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game meth definition.</returns>
        [DirectGameAccess]
        public new S1MethDefinition ToS1() =>
            this.S1MethDefinition;

        /// <summary>
        /// Represents the definition of a Meth product in the product framework.
        /// </summary>
        internal MethDefinition(S1MethDefinition definition)
            : base(definition)
        {
        }

        /// <summary>
        /// Creates an instance of this meth product with the specified quantity.
        /// </summary>
        /// <param name="quantity">The quantity of the product instance to create. Defaults to 1 if not specified.</param>
        /// <returns>An instance of <see cref="ItemInstance"/> representing the created meth product.</returns>
        public override ItemInstance CreateInstance(int quantity = 1) =>
            new ProductInstance(CrossType.As<ProductItemInstance>(
                S1MethDefinition.GetDefaultInstance(quantity)));

        /// <summary>
        /// Retrieves the list of properties associated with the meth product definition.
        /// </summary>
        /// <returns>A list of runtime-agnostic property wrappers that work on both Mono and IL2CPP.</returns>
        public List<PropertyBase> GetProperties()
        {
            var result = new List<PropertyBase>();
            var list = S1MethDefinition?.Properties;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                    result.Add(new ProductPropertyWrapper(list[i]));
            }
            return result;
        }
    }
}
