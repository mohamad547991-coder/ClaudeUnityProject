// ============================================================
// Accusation.cs
// The closing beat of the case: a physical evidence board on
// the study wall where the detective picks one of three
// suspects to charge with the forgery.
//
// Design notes (training scenario - crime scene investigation):
//  - The board is a real world object anchored to the wall, not
//    a head-locked menu, so the trainee physically walks up to it.
//  - Consequences are readable at a glance: each suspect card
//    shows a PROVEN / UNPROVEN marker so a correct-but-thin pick
//    is visibly different from a fully proven one.
//  - A WRONG name does NOT end the session. In training, mistakes
//    are material: the wrong charge is logged as a violation (V3),
//    Control explains WHY that suspect is cleared, and the board
//    stays usable. Nothing is learned by locking a trainee out.
//  - A charge only becomes sustained when the full evidence file
//    is held (ledger + photo + will); the hidden will therefore
//    sits on the critical path instead of being optional flavour.
//
// Place at: Assets/Scripts/Accusation.cs
// ============================================================
using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    /// <summary>One suspect card on the evidence board.</summary>
    [System.Serializable]
    public struct Suspect
    {
        public string Id;
        public string Name;
        public string Role;
        public string Charge;
        /// <summary>
        /// Why the evidence does NOT support charging this person. Shown by
        /// Control when the trainee names the wrong suspect, so a mistake
        /// teaches the exculpating fact instead of just counting strikes.
        /// </summary>
        public string Clearing;
        public bool IsCulprit;
    }

    /// <summary>
    /// The three names Mercer can put on the record. Exactly one is
    /// the forger behind the Meridian Gallery's copied signatures.
    /// </summary>
    public static class SuspectDatabase
    {
        public const string CulpritId = "corvin";

        public static readonly Suspect[] All =
        {
            new Suspect
            {
                Id = "adler",
                Name = "CURTIS ADLER",
                Role = "Gallery registrar",
                Charge = "Forged Voss's last three receipts.",
                Clearing = "the receipts are copies - the ledger shows whose hand copied them, and it is not his.",
                IsCulprit = false
            },
            new Suspect
            {
                Id = "fitch",
                Name = "MARTHA FITCH",
                Role = "Housekeeper",
                Charge = "Was inside the study that night.",
                Clearing = "her presence is expected - she works the house, and nothing ties her to the signatures.",
                IsCulprit = false
            },
            new Suspect
            {
                Id = CulpritId,
                Name = "ELIAS CORVIN",
                Role = "Gallery accounts clerk",
                Charge = "Review the signature trail and custody statement.",
                Clearing = "",
                IsCulprit = true
            }
        };
    }

    /// <summary>Result of one accusation, used to pick the ending text.</summary>
    public enum AccusationResult { CorrectUnproven, Conviction, CaseCollapsed }

    /// <summary>
    /// A pressable suspect card. Inherits WorldButton so the standard
    /// ray-interaction path (hover highlight + trigger press) applies,
    /// then forwards the press to the owning board.
    /// </summary>
    public class SuspectCard : WorldButton
    {
        public AccusationBoard Owner;
        public Suspect Suspect;
        public Text Marker;

        public override void OnActivated(RayInteractor r)
        {
            base.OnActivated(r);   // play beep + press animation
            if (Owner != null) Owner.Accuse(Suspect);
        }
    }

    /// <summary>
    /// Builds the world-space accusation board and drives the
    /// charge/ending flow. Owns the tally of wrong accusations and
    /// hands the outcome to GameManager.
    /// </summary>
    public class AccusationBoard : MonoBehaviour
    {
        const float CanvasHeightM = 0.82f;

        GameManager game;
        readonly System.Collections.Generic.List<SuspectCard> cards =
            new System.Collections.Generic.List<SuspectCard>();
        int wrongCount;
        bool boardUsed;
        bool locked;      // terminal: the board refuses further charges

        public int WrongCount { get { return wrongCount; } }

        // ------------------------------------------------------------
        //  Construction
        // ------------------------------------------------------------

        /// <summary>
        /// Builds the board anchored to a wall face. 'faceNormal' points
        /// INTO the room so the visible (-Z) canvas face looks at the
        /// player.
        /// </summary>
        public static AccusationBoard Create(Transform parent, Vector3 localPos, Vector3 faceNormal, GameManager game,
                                              Texture2D culpritPortrait = null)
        {
            GameObject root = new GameObject("AccusationBoard");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            UIFactory.Face(root.transform, faceNormal);

            AccusationBoard board = root.AddComponent<AccusationBoard>();
            board.Assemble(game, culpritPortrait);
            return board;
        }

        void Assemble(GameManager gameRef, Texture2D culpritPortrait = null)
        {
            game = gameRef;

            // dark backing panel + wooden frame (no colliders: the ray
            // should hit the card buttons, not the frame behind them).
            Build.Box("BoardBack", transform, new Vector3(0f, 0f, 0.012f),
                new Vector3(1.10f, 0.86f, 0.024f),
                Build.Mat("BoardFelt", new Color(0.10f, 0.11f, 0.13f), 0f, 0.15f), false);
            Build.Box("BoardFrameTop", transform, new Vector3(0f, 0.445f, 0f),
                new Vector3(1.16f, 0.05f, 0.05f),
                Build.Mat("BoardWood", new Color(0.24f, 0.17f, 0.11f), 0f, 0.3f), false);
            Build.Box("BoardFrameBot", transform, new Vector3(0f, -0.445f, 0f),
                new Vector3(1.16f, 0.05f, 0.05f),
                Build.Mat("BoardWood", new Color(0.24f, 0.17f, 0.11f), 0f, 0.3f), false);
            Build.Box("BoardFrameL", transform, new Vector3(-0.555f, 0f, 0f),
                new Vector3(0.05f, 0.94f, 0.05f),
                Build.Mat("BoardWood", new Color(0.24f, 0.17f, 0.11f), 0f, 0.3f), false);
            Build.Box("BoardFrameR", transform, new Vector3(0.555f, 0f, 0f),
                new Vector3(0.05f, 0.94f, 0.05f),
                Build.Mat("BoardWood", new Color(0.24f, 0.17f, 0.11f), 0f, 0.3f), false);

            Canvas canvas = UIFactory.WorldCanvas(transform, new Vector3(0f, 0f, -0.01f),
                1.06f, CanvasHeightM, 55, "AccuseCanvas");

            UIFactory.Text(canvas, "NAME ONE", 40, new Color(1f, 0.85f, 0.4f),
                new Vector2(0.04f, 0.86f), new Vector2(0.96f, 0.98f), TextAnchor.MiddleCenter, true);
            UIFactory.Text(canvas, "Three names. One forger. Control wants a name on the record.",
                20, new Color(0.62f, 0.66f, 0.74f),
                new Vector2(0.04f, 0.78f), new Vector2(0.96f, 0.86f), TextAnchor.MiddleCenter);

            // Three suspect cards. Each is a real button the ray presses.
            Suspect[] all = SuspectDatabase.All;
            for (int i = 0; i < all.Length; i++)
            {
                Suspect s = all[i];
                float top = 0.74f - i * 0.245f;
                float centreNorm = top - 0.075f;
                float localY = (centreNorm - 0.5f) * CanvasHeightM;

                SuspectCard card = WorldButton.CreateCard(transform,
                    new Vector3(0f, localY, -0.03f), 1.0f, 0.185f, s, this,
                    s.IsCulprit ? culpritPortrait : null);
                card.Marker = UIFactory.Text(card.CardCanvas, "", 20, new Color(1f, 0.45f, 0.45f),
                    new Vector2(0.57f, 0.03f), new Vector2(0.97f, 0.30f), TextAnchor.MiddleRight, true);
                cards.Add(card);
            }

            UIFactory.MakeOnTop(canvas);
            RefreshMarkers();
        }

        // ------------------------------------------------------------
        //  Marker refresh (a card reads PROVEN only with a full file)
        // ------------------------------------------------------------

        /// <summary>
        /// Re-reads the case file and updates every card's PROVEN / UNPROVEN
        /// marker. Called whenever new evidence lands, so finding the will late
        /// in the run visibly upgrades the board before the player commits.
        /// </summary>
        public void RefreshMarkers()
        {
            bool full = CaseFileIsFull();
            for (int i = 0; i < cards.Count; i++)
            {
                Text marker = cards[i].Marker;
                if (marker == null) continue;
                bool proven = full && cards[i].Suspect.IsCulprit;
                marker.text = proven ? "SUPPORTED" : (full ? "NOT SUPPORTED" : "REVIEW FILE");
                marker.color = proven
                    ? new Color(0.45f, 1f, 0.55f)
                    : new Color(1f, 0.45f, 0.45f);
            }
        }

        /// <summary>
        /// A charge only becomes a conviction when the ledger, the
        /// photograph AND the hidden will are all on the file. This is
        /// what puts the drawer/will back on the critical path.
        /// </summary>
        bool CaseFileIsFull()
        {
            EvidenceManager em = EvidenceManager.Instance;
            if (em == null) return false;
            return em.Has("ledger", "photo", "will") &&
                   (SecurityScenario.Instance == null || SecurityScenario.Instance.ReadyForCharge);
        }

        // ------------------------------------------------------------
        //  Accusation
        // ------------------------------------------------------------

        public void Accuse(Suspect s)
        {
            if (locked || (game != null && game.State == GameState.Ended)) return;

            if (!boardUsed)
            {
                boardUsed = true;
                AudioManager.Instance.Play("Paper", 0.7f);
            }

            bool full = CaseFileIsFull();

            if (!s.IsCulprit)
            {
                // Training rule: a wrong name is recorded and explained, never
                // punished by locking the trainee out of the exercise.
                wrongCount++;
                AudioManager.Instance.Play("Error", 0.9f);
                PlayerRig.Instance.Left.Haptic(0.9f, 0.25f);
                PlayerRig.Instance.Right.Haptic(0.9f, 0.25f);

                if (TrainingLog.Instance != null) TrainingLog.Instance.NoteWrongName(s);

                SubtitleManager.Instance.Say(
                    "Control: " + s.Name + " is cleared - " + s.Clearing +
                    " Log the evidence before you name anyone.", 7f, true);
                return;
            }

            Finish(full ? AccusationResult.Conviction : AccusationResult.CorrectUnproven, s);
        }

        void Finish(AccusationResult result, Suspect s)
        {
            // A sustained charge locks the board - the session is over. A
            // charge that is not sustained is NOT terminal: the trainee goes
            // back, recovers the missing evidence, and charges again.
            bool terminal = result == AccusationResult.Conviction;
            if (terminal) locked = true;

            if (result == AccusationResult.Conviction)
                AudioManager.Instance.Play("Success", 0.9f);
            else if (result == AccusationResult.CorrectUnproven)
                AudioManager.Instance.Play("Unlock", 0.8f);
            else
                AudioManager.Instance.Play("Error", 1f);

            if (game != null) game.ResolveCase(result, s, wrongCount);
        }
    }
}