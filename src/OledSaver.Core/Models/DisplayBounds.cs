namespace OledSaver.Core.Models;

public readonly record struct DisplayBounds(int Left, int Top, int Width, int Height)
{
	public int Right => Left + Width;

	public int Bottom => Top + Height;

	public bool Contains(int x, int y)
	{
		if (x >= Left && x < Right && y >= Top)
		{
			return y < Bottom;
		}
		return false;
	}
}
