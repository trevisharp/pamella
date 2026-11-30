App.Run<Home>(app =>
{
    app.Title = "Pamella playground";
    app.Size = (800, 600);
});

public interface Home : View
{
    void Design()
    {
        var bt = view(ctx =>
            Card(radius: 10, width: 100, height: 60, x: 400, y: 300)
        );

        Paint(() => bt());
    }
}