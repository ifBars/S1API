using S1API.Internal.Properties;
using UnityEngine;

namespace S1API.Property
{
    public partial class PropertyWrapper
    {
        /// <summary>
        /// Appends one employee idle point at a position. An employee waits there when it has nothing to do.
        /// </summary>
        /// <remarks>
        /// The game gives each employee the idle point at its employee index when the employee is assigned to the
        /// property, on hire and on load. The new point is therefore used only by the employee that later takes its
        /// index; employees already assigned keep their current point. Added points are scene objects and are not
        /// saved.
        /// </remarks>
        /// <param name="position">World position of the point.</param>
        /// <param name="rotation">World rotation; the employee turns to its forward once there.</param>
        /// <returns>The new point, a child of the property. Null when the property is gone; that is logged as a warning.</returns>
        public Transform? AddEmployeeIdlePoint(Vector3 position, Quaternion rotation) =>
            EmployeeIdlePointsRuntime.Add(InnerProperty, position, rotation);

        /// <summary>
        /// Makes sure the property has at least <paramref name="count"/> employee idle points. Missing points copy the
        /// position and rotation of the last one, so extra employees share that spot. Use
        /// <see cref="AddEmployeeIdlePoint"/> first for spots of your own.
        /// </summary>
        /// <remarks>
        /// Existing points are never moved or removed, and a <paramref name="count"/> at or below the current point
        /// count, including a negative one, does nothing. Like <see cref="AddEmployeeIdlePoint"/>, a new point is used
        /// only by the employee assigned at its index. Each missing point creates one GameObject, so pass the number of
        /// employees the property can hold rather than an arbitrarily large value.
        /// </remarks>
        /// <param name="count">The number of points the property should have.</param>
        public void EnsureEmployeeIdlePoints(int count) =>
            EmployeeIdlePointsRuntime.Ensure(InnerProperty, count, "EnsureEmployeeIdlePoints");
    }
}
