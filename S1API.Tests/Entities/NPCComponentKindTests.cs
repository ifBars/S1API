#if MONOMELON
using ScheduleOne.Economy;
using ScheduleOne.Employees;
using ScheduleOne.NPCs;
using S1NPC = S1API.Entities.NPC;

namespace S1API.Tests.Entities;

/// <summary>
/// Freezes which native NPC components count as plain or employee when S1API picks a template donor (issue #482).
/// IL2CPP reaches the same answers through the native type; only the managed (Mono) side is testable here.
/// </summary>
public sealed class NPCComponentKindTests
{
    [Fact]
    public void OnlyTheBaseNpcClassIsPlain()
    {
        Assert.True(S1NPC.IsExactNpcType(TestObjectFactory.CreateUninitialized<NPC>()));
        Assert.False(S1NPC.IsExactNpcType(TestObjectFactory.CreateUninitialized<SpecialCustomer>()));
        Assert.False(S1NPC.IsExactNpcType(TestObjectFactory.CreateUninitialized<Dealer>()));
        Assert.False(S1NPC.IsExactNpcType(TestObjectFactory.CreateUninitialized<Supplier>()));
        Assert.False(S1NPC.IsExactNpcType(TestObjectFactory.CreateUninitialized<Botanist>()));
    }

    [Fact]
    public void EmployeeSubclassesAreEmployees()
    {
        Assert.True(S1NPC.IsEmployeeType(TestObjectFactory.CreateUninitialized<Botanist>()));
        Assert.False(S1NPC.IsEmployeeType(TestObjectFactory.CreateUninitialized<NPC>()));
        Assert.False(S1NPC.IsEmployeeType(TestObjectFactory.CreateUninitialized<SpecialCustomer>()));
        Assert.False(S1NPC.IsEmployeeType(TestObjectFactory.CreateUninitialized<Dealer>()));
    }
}
#endif
