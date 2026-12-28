using S1API.Dialogues;

namespace S1API.Tests.Dialogues;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DialogueChoiceListenerCollection
{
    public const string Name = "Dialogue choice listeners";
}

[Collection(DialogueChoiceListenerCollection.Name)]
public sealed class DialogueChoiceListenerTests
{
    [Fact]
    public void EachRegistrationRunsOnlyItsOwnCallback()
    {
        try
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
        finally
        {
            DialogueChoiceListener.ResetState();
        }
    }

    [Fact]
    public void CallbacksFromBeforeASceneResetDoNotRun()
    {
        try
        {
            int calls = 0;
            Action<string> listener = DialogueChoiceListener.CreateListener("buy", () => calls++);

            DialogueChoiceListener.ResetState();
            listener("buy");

            Assert.Equal(0, calls);
        }
        finally
        {
            DialogueChoiceListener.ResetState();
        }
    }
}
