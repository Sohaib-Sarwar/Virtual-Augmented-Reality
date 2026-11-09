using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the three stages of the Lab 09 vault puzzle on the Control Panel.
/// Every method is called from an Inspector event (button On Click, socket
/// Select Entered / Exited), so the whole puzzle stays wired in the Inspector.
/// </summary>
public class PuzzleStatusBoard : MonoBehaviour
{
    [System.Serializable]
    public class Stage
    {
        public Image chip;
        public Image dot;
        public TextMeshProUGUI label;
    }

    public Stage keyRevealed = new Stage();
    public Stage gateOpen = new Stage();
    public Stage corePlaced = new Stage();
    public TextMeshProUGUI headline;

    public Color idleChip = new Color(0.12f, 0.16f, 0.24f, 1f);
    public Color doneChip = new Color(0.16f, 0.36f, 0.27f, 1f);
    public Color idleDot = new Color(0.45f, 0.5f, 0.56f, 1f);
    public Color doneDot = new Color(0.45f, 0.95f, 0.62f, 1f);

    bool m_Key, m_Gate, m_Core;

    void Start() { Refresh(); }

    public void SetKeyRevealed(bool value) { m_Key = value; Refresh(); }
    public void SetGateOpen(bool value) { m_Gate = value; Refresh(); }
    public void SetCorePlaced(bool value) { m_Core = value; Refresh(); }

    void Refresh()
    {
        Paint(keyRevealed, m_Key);
        Paint(gateOpen, m_Gate);
        Paint(corePlaced, m_Core);

        if (headline == null) return;
        if (m_Core) headline.text = "Vault solved — beacon online";
        else if (m_Gate) headline.text = "Carry the Star Core to the pedestal";
        else if (m_Key) headline.text = "Take the Gate Key to the vault";
        else headline.text = "Press Reveal Key to begin";
    }

    void Paint(Stage stage, bool done)
    {
        if (stage == null) return;
        if (stage.chip != null) stage.chip.color = done ? doneChip : idleChip;
        if (stage.dot != null) stage.dot.color = done ? doneDot : idleDot;
        if (stage.label != null) stage.label.alpha = done ? 1f : 0.7f;
    }
}
