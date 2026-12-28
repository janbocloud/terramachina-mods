using TerraMachina.Core;

namespace SlotExtension;

/// <summary>
/// ページの計算。ページは覚えず、選んでいるスロットの番号 (Backpack.Selected) から求める。
/// ゲームは 0〜9 しか使わないので、0〜59 に広げる (Patches.cs)
/// </summary>
public static class Pages
{
	public const int Size = Items.HotbarSize;
	public const int Count = Items.SlotCount / Size;

	public static int Of(Backpack? bag) => bag == null ? 0 : Math.Clamp(bag.Selected / Size, 0, Count - 1);

	public static int Move(int page, int step) => (page + step + Count) % Count;
}
