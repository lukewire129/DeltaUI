using Nuri.UI.Dsl;
using Nuri.UI.Values;

namespace HelloNuri.Components;

public sealed class AppComponent : Component
{
    public override IElement Render()
    {
        var (count, setCount) = useState(0);

        return
            Div(
                Text("Hello Nuri")
                    .FontSize(22)
                    .FontWeight(FontWeightValue.Bold)
                    .FontColor("#F8FAFC"),
                Text($"Count: {count}")
                    .FontSize(15)
                    .FontColor("#94A3B8"),
                Button("Increment", () => setCount(current => current + 1)),
                Button("Reset", () => setCount(_ => 0))
            )
            .Padding(24)
            .Background("#0F172A");
    }
}
