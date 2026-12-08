
using UnityEngine;

public class GeneratorMoveIndicators : MonoBehaviour
{
    [Header("Puzzle")]
    [SerializeField] private GeneratorPuzzle puzzle;

    [Header("Move Lamps")]
    [SerializeField]
    private GeneratorMoveLamp[] lamps =
        new GeneratorMoveLamp[7];

    [Header("Testing")]
    [SerializeField] private bool poweredOnForTesting = true;

    private bool isPowered;
    private int lastShownMoves = -1;

    private void Awake()
    {
        isPowered = poweredOnForTesting;
    }

    private void Start()
    {
        if (puzzle == null)
        {
            Debug.LogError("[MoveIndicators] Puzzle is not assigned!");
            return;
        }

        Debug.Log("[MoveIndicators] Available moves: " + puzzle.MovesLeft);

        TurnOn();
    }

    private void Update()
    {
        if (!isPowered || puzzle == null)
            return;

        if (puzzle.MovesLeft != lastShownMoves)
        {
            RefreshIndicators();
        }
    }

    public void TurnOn()
    {
        isPowered = true;
        lastShownMoves = -1;

        RefreshIndicators();
    }

    public void TurnOff()
    {
        isPowered = false;
        lastShownMoves = -1;

        foreach (GeneratorMoveLamp lamp in lamps)
        {
            if (lamp != null)
                lamp.SetLit(false);
        }
    }

    private void RefreshIndicators()
    {
        if (!isPowered || puzzle == null)
            return;

        int moves = Mathf.Clamp(
            puzzle.MovesLeft,
            0,
            lamps.Length
        );

        for (int i = 0; i < lamps.Length; i++)
        {
            if (lamps[i] != null)
            {
                lamps[i].SetLit(i < moves);
            }
        }

        lastShownMoves = puzzle.MovesLeft;
    }
}
