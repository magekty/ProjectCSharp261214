using BloodyAmnesia.Data;
using BloodyAmnesia.Engine;

namespace BloodyAmnesia.Scenes;

public abstract class GameScene
{
    protected DataManager Data { get; }
    protected JuiceSystem Juice { get; }

    protected GameScene(DataManager data, JuiceSystem juice)
    {
        Data = data;
        Juice = juice;
    }

    public virtual void OnEnter() { }

    public abstract void Render(Terminal term);
}
