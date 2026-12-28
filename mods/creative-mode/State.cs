namespace CreativeMode;

/// <summary>機能の ON/OFF と段階。メモリにだけ置き、保存しない (セーブデータを開き直すと全部 OFF に戻る)</summary>
internal static class State
{
	public static bool Invincible;
	public static bool FastCharge;
	public static bool InfiniteHover;
	public static bool FreeFlight;
	public static bool FreeCamera;
	public static bool InfinitePower;
	public static bool InfinitePlacement;
	public static bool ResearchControl;

	/// <summary>メニューを開いている間はプレイヤーを止める (検索欄に打った WASD で動かないように)</summary>
	public static bool MenuOpen;

	/// <summary>個人電力の回復の倍率 (ゲームの通常の回復は 60 秒で満タン)</summary>
	public const float ChargeMultiplier = 10f;

	/// <summary>自由飛行の速さ (px/秒)。Shift で 3 倍。移動速度の倍率もかかる</summary>
	public const float FlightSpeed = 400f;

	/// <summary>フリーカメラの速さ (画面上の px/秒)。Shift で 3 倍。移動速度の倍率もかかる</summary>
	public const float CameraSpeed = 700f;

	public static readonly float[] MoveSteps = { 0.25f, 0.5f, 1f, 1.5f, 2f, 3f, 5f };
	public const int NormalMove = 2;
	public static int MoveIndex = NormalMove;
	public static float MoveMultiplier => MoveSteps[MoveIndex];

	/// <summary>ゲームの更新で必要なメンバーが見つからず、使えない機能 (キーは Feature の定数)</summary>
	public static readonly HashSet<string> Unavailable = new(StringComparer.Ordinal);

	public static bool Available(string feature) => !Unavailable.Contains(feature);

	public static void Reset()
	{
		Invincible = FastCharge = InfiniteHover = FreeFlight = FreeCamera = InfinitePower = InfinitePlacement = ResearchControl = false;
		MoveIndex = NormalMove;
	}

	/// <summary>止まった機能を OFF にする</summary>
	public static void TurnOff(string feature)
	{
		switch (feature)
		{
			case Feature.Step: FastCharge = InfiniteHover = FreeFlight = FreeCamera = false; MoveIndex = NormalMove; break;
			case Feature.Invincible: Invincible = false; break;
			case Feature.Camera: FreeCamera = false; break;
			case Feature.Power: InfinitePower = false; break;
			case Feature.Placement: InfinitePlacement = false; break;
			case Feature.Research: ResearchControl = false; break;
			case Feature.Move: MoveIndex = NormalMove; break;
		}
	}
}

internal static class Feature
{
	public const string Invincible = "invincible";
	public const string Camera = "camera";
	public const string Move = "move";
	public const string Power = "power";
	public const string Placement = "placement";
	public const string Research = "research";
	public const string Items = "items";
	public const string Map = "map";
	public const string Teleport = "teleport";
	public const string Demolition = "demolition";
	public const string Nodes = "nodes";
	/// <summary>StepPlayer のパッチ。回復・ホバー・自由飛行・移動速度・フリーカメラが使う</summary>
	public const string Step = "step";
}
