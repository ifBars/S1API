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
    public void OnlyCallbacksFromAfterASceneResetRun()
    {
        try
        {
            var calls = new List<string>();
            Action<string> before = DialogueChoiceListener.CreateListener("buy", () => calls.Add("before"));

            DialogueChoiceListener.ResetState();
            Action<string> after = DialogueChoiceListener.CreateListener("buy", () => calls.Add("after"));
            before("buy");
            after("buy");

            Assert.Equal(new[] { "after" }, calls);
        }
        finally
        {
            DialogueChoiceListener.ResetState();
        }
    }
}
