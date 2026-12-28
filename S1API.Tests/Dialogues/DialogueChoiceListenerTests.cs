using S1API.Dialogues;

namespace S1API.Tests.Dialogues;

public sealed class DialogueChoiceListenerTests
{
    [Fact]
    public void EachRegistrationRunsOnlyItsOwnCallback()
    {
        var calls = new List<string>();
        Action<string> first = DialogueChoiceListener.CreateListener("buy", () => calls.Add("first"));
        Action<string> second = DialogueChoiceListener.CreateListener("sell", () => calls.Add("second"));

        foreach (string choice in new[] { "buy", "sell", "leave" })
        {
            first(choice);
            second(choice);
        }

        Assert.Equal(new[] { "first", "second" }, calls);
    }

    [Fact]
    public void CallbacksFromBeforeASceneResetDoNotRun()
    {
        int calls = 0;
        Action<string> listener = DialogueChoiceListener.CreateListener("buy", () => calls++);

        DialogueChoiceListener.ResetState();
        listener("buy");

        Assert.Equal(0, calls);
    }
}
