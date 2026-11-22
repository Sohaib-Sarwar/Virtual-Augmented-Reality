using UnityEngine;
using TMPro;

// Keeps the score of the throwing game and shows it on the Score Board.
// Lab task: endless game that ends after three misses (not necessarily in a row).
// The best score and the name of its player are kept in PlayerPrefs, and a start
// panel with the best score and a Play button is shown before every game.
public class ScoreManager : MonoBehaviour
{
    public int maxMisses = 3;
    public TMP_Text scoreText;
    public GameObject gameOverPanel;
    public TMP_Text finalScoreText;
    public TMP_InputField nameInput;

    [Header("Start Panel")]
    public GameObject startPanel;
    public TMP_Text bestText;
    public TMP_Text statusText;

    const string BestScoreKey = "BestScore";
    const string BestPlayerKey = "BestPlayer";

    int hits;
    int missesLeft;
    bool playing;   // throws only count between Play and the third miss

    void Start()
    {
        // Mini Task 4: read back the last saved name and score
        string lastPlayer = PlayerPrefs.GetString("LastPlayer", "none");
        int lastScore = PlayerPrefs.GetInt("LastScore", 0);
        Debug.Log("Last saved player: " + lastPlayer + ", score: " + lastScore);

        ShowStartPanel("");
    }

    // Called by the Play button on the Start Panel
    public void StartGame()
    {
        hits = 0;
        missesLeft = maxMisses;
        playing = true;
        startPanel.SetActive(false);
        gameOverPanel.SetActive(false);
        scoreText.gameObject.SetActive(true);
        UpdateScoreText();
    }

    public void AddHit()
    {
        if (!playing) return;
        Debug.Log("Hit");   // Mini Task 3
        hits++;
        UpdateScoreText();
    }

    public void AddMiss()
    {
        if (!playing) return;
        Debug.Log("Miss");  // Mini Task 3
        missesLeft--;
        UpdateScoreText();
        if (missesLeft == 0) EndGame();
    }

    void UpdateScoreText()
    {
        scoreText.text = "Hits: " + hits + "\nMisses left: " + missesLeft;
    }

    void EndGame()
    {
        playing = false;
        finalScoreText.text = "<size=70%><color=#E5484D>GAME OVER</color></size>\nScore: " + hits;
        scoreText.gameObject.SetActive(false);
        nameInput.text = "";
        gameOverPanel.SetActive(true);
    }

    // Called by the Save button
    public void SaveScore()
    {
        string playerName = nameInput.text.Trim();
        if (playerName == "") playerName = "Player";

        PlayerPrefs.SetString("LastPlayer", playerName);
        PlayerPrefs.SetInt("LastScore", hits);

        // Only a higher score replaces the best score
        string status = "Saved: " + playerName + " - " + hits;
        if (!PlayerPrefs.HasKey(BestScoreKey) || hits > PlayerPrefs.GetInt(BestScoreKey))
        {
            PlayerPrefs.SetInt(BestScoreKey, hits);
            PlayerPrefs.SetString(BestPlayerKey, playerName);
            status = "New best score!";
        }
        PlayerPrefs.Save();

        ShowStartPanel(status);
    }

    // Called by the Play Again button: start a new game straight away
    public void Restart()
    {
        StartGame();
    }

    void ShowStartPanel(string status)
    {
        playing = false;
        gameOverPanel.SetActive(false);
        scoreText.gameObject.SetActive(false);
        startPanel.SetActive(true);

        if (PlayerPrefs.HasKey(BestScoreKey))
            bestText.text = "<size=55%><color=#8E98A4>BEST SCORE</color></size>\n"
                          + PlayerPrefs.GetInt(BestScoreKey) + "  <size=70%>" + PlayerPrefs.GetString(BestPlayerKey) + "</size>";
        else
            bestText.text = "<size=55%><color=#8E98A4>BEST SCORE</color></size>\n<size=70%>No score yet</size>";

        statusText.text = status;
    }
}
