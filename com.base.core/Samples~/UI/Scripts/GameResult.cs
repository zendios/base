using System;
using System.Collections.Generic;

/// <summary>
/// One game, passed as the data of GameState WaitWin / Win / WaitLose / Lose: UIPopupResult shows it, the game and
/// UIPopupRevive read the revive part. A game builds its own (level, stars and score, or place, distance and
/// coins picked) and passes it to GameStateManager.
/// </summary>
[Serializable]
public class GameResult
{
    /// <summary>One line of the result: "Score", "1,250", +125 coins.</summary>
    [Serializable]
    public class Row
    {
        public string title;
        public string detail;
        public int coins;
    }

    public bool isWin;
    /// <summary>0 to 3 (0 = no star shown).</summary>
    public int stars;
    public string description;
    /// <summary>The game so far, shown by the revive popup ("350 m", "Score 1,200").</summary>
    public string progress;
    public List<Row> rows = new List<Row>();
    public int revives;
    /// <summary>Revives still allowed (set when the player fails): the game offers one when above 0.</summary>
    public int revivesLeft;

    /// <summary>Coins of every row.</summary>
    public int Total
    {
        get
        {
            int total = 0;
            foreach (var row in rows)
                total += row.coins;
            return total;
        }
    }

    public void Add(string rowTitle, string detail, int coins) =>
        rows.Add(new Row { title = rowTitle, detail = detail, coins = coins });
}
