using System.Reflection;
using Godot;
using TerraMachina;
using Vector2 = Godot.Vector2;

namespace CreativeMode;

/// <summary>WorldView の cinematicFocus (カメラを固定する場所) を毎フレーム動かす。null に戻すと、ふだんの追従に戻る</summary>
internal static class FreeCamera
{
	private static readonly FieldInfo Focus = Reflect.Field(typeof(WorldView), "cinematicFocus");
	private static readonly FieldInfo Follow = Reflect.Field(typeof(WorldView), "follow");
	private static bool active;
	private static Vector2 position;

	public static void Update(TerraMachina.Game game, float delta, bool typing)
	{
		WorldView? view = game.WorldView;
		if (view == null) return;
		if (!Entry.Usable || !State.FreeCamera)
		{
			if (active) Focus.SetValue(view, null);
			active = false;
			return;
		}
		if (!active)
		{
			position = (Vector2)Follow.GetValue(view)!;
			active = true;
		}
		if (!typing && !game.Ui.BlocksGameplay)
		{
			Vector2 direction = new(Axis(game, "right") - Axis(game, "left"), Axis(game, "down") - Axis(game, "vehicle_boost"));
			if (direction != Vector2.Zero)
			{
				float speed = State.CameraSpeed / Math.Max(0.1f, view.ViewZoom) * State.MoveMultiplier * (Input.IsPhysicalKeyPressed(Key.Shift) ? 3f : 1f);
				position += direction.Normalized() * speed * delta;
			}
		}
		Focus.SetValue(view, (Vector2?)position);
	}

	/// <summary>移動のキー (設定で変えたものも) が押されているか</summary>
	private static float Axis(TerraMachina.Game game, string action)
	{
		for (int i = 0; i < GameControls.Slots; i++)
		{
			GameBinding binding = game.Controls.Get(action, i);
			if (binding.Key != Key.None && Input.IsPhysicalKeyPressed(binding.Key)) return 1f;
		}
		return 0f;
	}
}
