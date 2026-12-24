using System;
using System.Linq;
using System.Reflection;
using S1API.Entities;
using S1API.Entities.Dialogue;
using S1API.Internal.Dialogues;
using S1API.Messaging;

namespace S1API.Tests.Entities;

#pragma warning disable CS0618 // The legacy dialogue database surface is obsolete but must keep working.

public sealed class NPCDialogueLinesCompatibilityTests
{
    [Theory]
    [InlineData("Generic", "my_intro", "my_intro")]
    [InlineData("generic", "my_intro", "my_intro")]
    [InlineData("Greetings", "morning_greeting", "Greeting/morning_greeting")]
    [InlineData("Reactions", "hurt", "Reaction/hurt")]
    [InlineData("reactions", "GREETING", "Reaction/GREETING")]
    [InlineData("Customer", "post_deal_recommend_dealer", "Customer/post_deal_recommend_dealer")]
    [InlineData("Supplier", "unlocked", "Supplier/unlocked")]
    [InlineData("Questions", "HOW_ARE_YOU", "Questions/HOW_ARE_YOU")]
    public void ModuleEntriesMapToNativeDialogueKeys(string moduleName, string key, string expected)
    {
        Assert.Equal(expected, DialogueDatabaseBuilder.ToDialogueKey(moduleName, key));
    }

    [Fact]
    public void BuilderKeepsLegacyValidationAndOrder()
    {
        var builder = new DialogueDatabaseBuilder()
            .WithGeneric("first", "a", "b")
            .WithGeneric("", "ignored")
            .WithGeneric("ignored", null!)
            .WithModuleEntry("Reactions", "hurt", "Ow")
            .WithModuleEntry("", "ignored", "x")
            .WithModuleEntry("Reactions", "", "x")
            .WithModuleEntry("Reactions", "ignored", null!)
            .WithGeneric("empty");

        var entries = builder.BuildInternal();

        Assert.Equal(new[] { "first", "Reaction/hurt", "empty" }, entries.Select(entry => entry.Key).ToArray());
        Assert.Equal(new[] { "a", "b" }, entries[0].Value);
        Assert.Equal(new[] { "Ow" }, entries[1].Value);
        Assert.Empty(entries[2].Value);
    }

    [Fact]
    public void VariantsDropNullAndWhitespaceLikeTheNativeLoader()
    {
        Assert.Equal(new[] { "a", " b " }, DialogueLineOverrides.CleanVariants(new[] { "a", null!, "", "   ", " b " }));
        Assert.Empty(DialogueLineOverrides.CleanVariants(null));
        Assert.Empty(DialogueLineOverrides.CleanVariants(Array.Empty<string>()));
    }

    [Fact]
    public void KeysNormalizeLikeNativeLookups()
    {
        Assert.Equal("greeting/generic_greeting", DialogueLineOverrides.NormalizeKey("Greeting/Generic_Greeting"));
    }

    [Fact]
    public void LineApiIsAdditiveStringOnlyAndFluent()
    {
        MethodInfo? set = typeof(NPCDialogue).GetMethod(
            nameof(NPCDialogue.SetDialogueLines),
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(string), typeof(string[]) },
            null);
        Assert.NotNull(set);
        Assert.Equal(typeof(NPCDialogue), set!.ReturnType);
        Assert.Equal(new[] { "key", "variants" }, set.GetParameters().Select(parameter => parameter.Name).ToArray());
        Assert.NotNull(set.GetParameters()[1].GetCustomAttribute<ParamArrayAttribute>());

        MethodInfo? get = typeof(NPCDialogue).GetMethod(
            nameof(NPCDialogue.GetDialogueLine),
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(string) },
            null);
        Assert.NotNull(get);
        Assert.Equal(typeof(string), get!.ReturnType);
    }

    [Theory]
    [InlineData(nameof(NPCDialogue.BuildAndSetDatabase))]
    [InlineData(nameof(NPCDialogue.OverrideText))]
    public void LegacyNpcDialogueMembersStayAvailableAsWarnings(string memberName)
    {
        MethodInfo? method = typeof(NPCDialogue).GetMethod(memberName, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);
        ObsoleteAttribute? obsolete = method!.GetCustomAttribute<ObsoleteAttribute>();
        Assert.NotNull(obsolete);
        Assert.False(obsolete!.IsError);
    }

    [Theory]
    [InlineData(nameof(DialogueDatabaseBuilder.WithGeneric))]
    [InlineData(nameof(DialogueDatabaseBuilder.WithModuleEntry))]
    public void LegacyBuilderMembersStayAvailableAsWarnings(string memberName)
    {
        MethodInfo? method = typeof(DialogueDatabaseBuilder).GetMethod(memberName, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);
        Assert.Equal(typeof(DialogueDatabaseBuilder), method!.ReturnType);
        Assert.False(method.GetCustomAttribute<ObsoleteAttribute>()!.IsError);
    }

    [Fact]
    public void WorldspaceMembersKeepTheirSignatures()
    {
        MethodInfo? reaction = typeof(NPCDialogue).GetMethod(nameof(NPCDialogue.PlayReaction));
        Assert.NotNull(reaction);
        Assert.Equal(
            new[] { "key", "durationSeconds", "network" },
            reaction!.GetParameters().Select(parameter => parameter.Name).ToArray());
        Assert.Equal(-1f, reaction.GetParameters()[1].DefaultValue);
        Assert.Equal(false, reaction.GetParameters()[2].DefaultValue);

        MethodInfo? worldText = typeof(NPCDialogue).GetMethod(nameof(NPCDialogue.ShowWorldText));
        Assert.NotNull(worldText);
        Assert.Null(worldText!.GetCustomAttribute<ObsoleteAttribute>());

        MethodInfo? stopOverride = typeof(NPCDialogue).GetMethod(nameof(NPCDialogue.StopOverride));
        Assert.NotNull(stopOverride);
        Assert.Null(stopOverride!.GetCustomAttribute<ObsoleteAttribute>());
    }
}

public sealed class ResponseManagedStateTests
{
    [Fact]
    public void NewResponseStartsEmptyLikeTheLegacyNativeResponse()
    {
        var response = new Response();

        Assert.Null(response.Text);
        Assert.Null(response.Label);
        Assert.Null(response.OnTriggered);
    }

    [Fact]
    public void PropertiesRoundTripWithoutTheGame()
    {
        Action callback = () => { };
        var response = new Response
        {
            Text = "Sure",
            Label = "ACCEPT",
            OnTriggered = callback
        };

        Assert.Equal("Sure", response.Text);
        Assert.Equal("ACCEPT", response.Label);
        Assert.Same(callback, response.OnTriggered);

        response.OnTriggered = null;
        Assert.Null(response.OnTriggered);
    }
}
