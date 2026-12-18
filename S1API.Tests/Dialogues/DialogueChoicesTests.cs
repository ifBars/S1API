using S1API.Dialogues;
using S1API.Internal.Dialogues;

namespace S1API.Tests.Dialogues;

public sealed class DialogueChoicesTests : IDisposable
{
    private readonly List<string> _log = new();

    public DialogueChoicesTests()
    {
        DialogueChoiceRegistry.ResetForTesting();
        DialogueChoiceRegistry.LogSinkForTesting = _log.Add;
    }

    public void Dispose()
    {
        DialogueChoiceRegistry.ResetForTesting();
        DialogueChoiceRegistry.LogSinkForTesting = null;
    }

    [Fact]
    public void ChoicesOfTwoModsOnOneMenuAreBothShownInOrder()
    {
        DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "mod_a", Text = "A" });
        DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "mod_b", Text = "B" });

        List<DialogueChoiceRegistration> shown = DialogueChoiceRegistry.ShownChoices("ray_hoffman", "Realtor_SellProperty", "ENTRY");

        Assert.Equal(new[] { "mod_a", "mod_b" }, shown.Select(s => s.Label));
    }

    [Fact]
    public void ChoiceMatchesOnlyItsNpcNodeAndConversation()
    {
        DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec
        {
            Label = "agent_only",
            ConversationName = "Realtor_SellProperty"
        });

        Assert.Single(DialogueChoiceRegistry.ShownChoices("ray_hoffman", "Realtor_SellProperty", "ENTRY"));
        Assert.Empty(DialogueChoiceRegistry.ShownChoices("ray_hoffman", "Generic", "ENTRY"));
        Assert.Empty(DialogueChoiceRegistry.ShownChoices("ray_hoffman", "Realtor_SellProperty", "CONFIRM"));
        Assert.Empty(DialogueChoiceRegistry.ShownChoices("jeremy_wilkinson", "Realtor_SellProperty", "ENTRY"));
    }

    [Fact]
    public void IsShownIsEvaluatedEachTimeAndAThrowHidesOnlyThatChoice()
    {
        bool open = false;
        DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "toggle", IsShown = () => open });
        DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "broken", IsShown = () => throw new InvalidOperationException() });
        DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "always" });

        Assert.Equal(new[] { "always" }, DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Select(s => s.Label));
        open = true;
        Assert.Equal(new[] { "toggle", "always" }, DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Select(s => s.Label));
        Assert.Contains(_log, line => line.StartsWith("error: S1API.Tests: IsShown of choice 'broken' threw"));
    }

    [Fact]
    public void DisposeRemovesTheChoice()
    {
        IDisposable handle = DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "temp" });

        handle.Dispose();
        handle.Dispose();

        Assert.Empty(DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY"));
    }

    [Fact]
    public void HideFollowsItsConditionAndStopsAfterDispose()
    {
        bool hidden = true;
        IDisposable handle = DialogueChoices.Hide("ray_hoffman", "storageunit", () => hidden);

        Assert.True(DialogueChoiceRegistry.IsHidden("ray_hoffman", "storageunit"));
        Assert.False(DialogueChoiceRegistry.IsHidden("ray_hoffman", "bungalow"));
        Assert.False(DialogueChoiceRegistry.IsHidden("jeremy_wilkinson", "storageunit"));
        hidden = false;
        Assert.False(DialogueChoiceRegistry.IsHidden("ray_hoffman", "storageunit"));
        hidden = true;
        handle.Dispose();
        Assert.False(DialogueChoiceRegistry.IsHidden("ray_hoffman", "storageunit"));
    }

    [Theory]
    [InlineData(null, false, 3)]
    [InlineData(null, true, 2)]
    [InlineData("buy_business", false, 2)]
    [InlineData("buy_business", true, 2)]
    [InlineData("buy_property", true, 1)]
    [InlineData("missing", true, 2)]
    [InlineData("missing", false, 3)]
    public void InsertIndexUsesAnchorThenBeforeLastThenEnd(string? after, bool beforeLast, int expected)
    {
        var labels = new List<string?> { "buy_property", "buy_business", "" };
        var spec = new DialogueChoiceSpec { Label = "new", InsertAfterLabel = after, InsertBeforeLastChoice = beforeLast };

        Assert.Equal(expected, DialogueChoiceRegistry.InsertIndex(labels, spec));
    }

    [Fact]
    public void InsertBeforeLastOnAnEmptyMenuAppends()
    {
        var spec = new DialogueChoiceSpec { Label = "new", InsertBeforeLastChoice = true };

        Assert.Equal(0, DialogueChoiceRegistry.InsertIndex(new List<string?>(), spec));
    }

    [Fact]
    public void CheckEnabledReturnsReasonAndTreatsAThrowAsEnabled()
    {
        var disabled = new DialogueChoiceSpec { Label = "d", IsEnabled = () => false, DisabledReason = "Need $200" };
        var broken = new DialogueChoiceSpec { Label = "b", IsEnabled = () => throw new InvalidOperationException() };

        Assert.False(DialogueChoiceRegistry.CheckEnabled(Register(disabled), out string reason));
        Assert.Equal("Need $200", reason);
        Assert.True(DialogueChoiceRegistry.CheckEnabled(Register(broken), out _));
        Assert.True(DialogueChoiceRegistry.CheckEnabled(Register(new DialogueChoiceSpec { Label = "e" }), out _));
        Assert.Contains(_log, line => line.StartsWith("error: S1API.Tests: IsEnabled of choice 'b' threw"));
    }

    private static DialogueChoiceRegistration Register(DialogueChoiceSpec spec)
    {
        DialogueChoices.Add("ray_hoffman", "ENTRY", spec);
        return DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Single(r => ReferenceEquals(r.Spec, spec));
    }

    [Fact]
    public void RunChosenRunsTheCallbackAndSwallowsAThrow()
    {
        int runs = 0;
        var spec = new DialogueChoiceSpec { Label = "pick", OnChosen = () => runs++ };
        var broken = new DialogueChoiceSpec { Label = "boom", OnChosen = () => throw new InvalidOperationException() };
        DialogueChoices.Add("ray_hoffman", "ENTRY", spec);
        DialogueChoices.Add("ray_hoffman", "ENTRY", broken);
        List<DialogueChoiceRegistration> shown = DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY");

        DialogueChoiceRegistry.RunChosen(shown[0]);
        DialogueChoiceRegistry.RunChosen(shown[1]);

        Assert.Equal(1, runs);
        Assert.Contains(_log, line => line.StartsWith("error: S1API.Tests: OnChosen of choice 'boom' threw"));
    }

    [Fact]
    public void OwnerIsStillNamedWhenTheCallbackDisposesItsOwnRegistrationAndThrows()
    {
        IDisposable? handle = null;
        handle = DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec
        {
            Label = "once",
            OnChosen = () =>
            {
                handle!.Dispose();
                throw new InvalidOperationException();
            }
        });
        DialogueChoiceRegistration registration = DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Single();

        DialogueChoiceRegistry.RunChosen(registration);

        Assert.Contains(_log, line => line.StartsWith("error: S1API.Tests: OnChosen of choice 'once' threw"));
        Assert.DoesNotContain(_log, line => line.Contains("unknown mod"));
    }

    [Fact]
    public void FindBoundReturnsOnlyTheRowsOfTheMenuThatWasBound()
    {
        var spec = new DialogueChoiceSpec { Label = "mod_row" };
        DialogueChoices.Add("ray_hoffman", "ENTRY", spec);
        DialogueChoiceRegistration registration = DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Single();
        object handler = new object();

        DialogueChoiceRegistry.Bind(handler, registration);

        Assert.Same(registration, DialogueChoiceRegistry.FindBound(handler, "mod_row"));
        Assert.Null(DialogueChoiceRegistry.FindBound(handler, "buy_property"));
        Assert.Null(DialogueChoiceRegistry.FindBound(new object(), "mod_row"));
    }

    [Fact]
    public void ARegistrationKeepsTheLabelItHadWhenItWasAdded()
    {
        var spec = new DialogueChoiceSpec { Label = "first" };
        DialogueChoices.Add("ray_hoffman", "ENTRY", spec);

        spec.Label = "second";
        spec.Text = "Changed";

        DialogueChoiceRegistration registration = DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Single();
        Assert.Equal("first", registration.Label);
        Assert.Equal("Changed", registration.Spec.Text);
    }

    [Fact]
    public void ADisabledRegistrationReportsItsOwnReasonEvenWhenAnotherOneIsEnabled()
    {
        var disabled = new DialogueChoiceSpec { Label = "a", IsEnabled = () => false, DisabledReason = "No cash" };
        var enabled = new DialogueChoiceSpec { Label = "b" };
        DialogueChoices.Add("ray_hoffman", "ENTRY", disabled);
        DialogueChoices.Add("ray_hoffman", "ENTRY", enabled);
        List<DialogueChoiceRegistration> shown = DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY");

        Assert.False(DialogueChoiceRegistry.CheckEnabled(shown[0], out string reason));
        Assert.Equal("No cash", reason);
        Assert.True(DialogueChoiceRegistry.CheckEnabled(shown[1], out _));
    }

    [Fact]
    public void BindingsEndWithTheMenuRebuildTheSceneChangeOrTheRegistration()
    {
        var spec = new DialogueChoiceSpec { Label = "temp" };
        IDisposable handle = DialogueChoices.Add("ray_hoffman", "ENTRY", spec);
        DialogueChoiceRegistration registration = DialogueChoiceRegistry.ShownChoices("ray_hoffman", null, "ENTRY").Single();
        object handler = new object();
        DialogueChoiceRegistry.Bind(handler, registration);

        DialogueChoiceRegistry.ClearBindings(new object());
        Assert.Same(registration, DialogueChoiceRegistry.FindBound(handler, "temp"));
        DialogueChoiceRegistry.ClearBindings(handler);
        Assert.Null(DialogueChoiceRegistry.FindBound(handler, "temp"));

        DialogueChoiceRegistry.Bind(handler, registration);
        DialogueChoiceRegistry.ClearAllBindings();
        Assert.Null(DialogueChoiceRegistry.FindBound(handler, "temp"));

        DialogueChoiceRegistry.Bind(handler, registration);
        handle.Dispose();
        Assert.Null(DialogueChoiceRegistry.FindBound(handler, "temp"));
    }

    [Fact]
    public void AddAndDisposeLogOnlyAtDebugLevel()
    {
        IDisposable choice = DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = "quiet" });
        IDisposable hide = DialogueChoices.Hide("ray_hoffman", "storageunit", () => true);
        choice.Dispose();
        hide.Dispose();

        Assert.Equal(4, _log.Count);
        Assert.All(_log, line => Assert.StartsWith("debug: ", line));
    }

    [Fact]
    public void AddRejectsMissingArguments()
    {
        Assert.Throws<ArgumentException>(() => DialogueChoices.Add("", "ENTRY", new DialogueChoiceSpec { Label = "x" }));
        Assert.Throws<ArgumentException>(() => DialogueChoices.Add("ray_hoffman", "", new DialogueChoiceSpec { Label = "x" }));
        Assert.Throws<ArgumentNullException>(() => DialogueChoices.Add("ray_hoffman", "ENTRY", null!));
        Assert.Throws<ArgumentException>(() => DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec()));
        Assert.Throws<ArgumentException>(() => DialogueChoices.Add("ray_hoffman", "ENTRY", new DialogueChoiceSpec { Label = " \t" }));
    }
}
