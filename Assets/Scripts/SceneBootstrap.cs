// ============================================================
// SceneBootstrap.cs
// Builds the whole playable scene from code in Awake: the managers,
// the interview room, the police station, the session menu and the
// global atmosphere. The scene file only holds this one component.
// (The original "curator's study" puzzle room that used to be built
// here was retired; see _Archive_Unused in the project folder.)
// ============================================================
using UnityEngine;

namespace CuratorStudy
{
    public class SceneBootstrap : MonoBehaviour
    {
        void OnDestroy() { RuntimeAssets.Release(); }

        void Awake()
        {
            int mobile = System.Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile >= 0) QualitySettings.SetQualityLevel(mobile, true);
            GameEvents.Reset();

            // ---------- managers (creation order matters) ----------
            // The session evaluator exists before everything else so that no
            // event raised during setup or play can slip past the log.
            NewGO("TrainingLog").AddComponent<TrainingLog>();

            PlayerRig rig = NewGO("Player").AddComponent<PlayerRig>();
            rig.transform.position = PoliceStation.Reception + new Vector3(0f, 0f, 0.8f);

            NewGO("AudioManager").AddComponent<AudioManager>();
            NewGO("Subtitles").AddComponent<SubtitleManager>();
            NewGO("ScreenFader").AddComponent<ScreenFader>();

            EvidenceManager evidence = NewGO("Evidence").AddComponent<EvidenceManager>();
            RegisterEvidence(evidence);

            GameManager game = NewGO("GameManager").AddComponent<GameManager>();

            // ---------- the world ----------
            game.InterrogationMode = true;
            GameObject room = NewGO("InterrogationRoom");
            room.AddComponent<InterrogationRoom>().BuildRoom(game);
            InterviewProps.Create();
            InterviewLighting.Apply(room.transform);
            InterviewAtmosphereFX.Build(room.transform);
            GameObject station = NewGO("PoliceStation");
            station.AddComponent<PoliceStation>().BuildStation(null, null, null);
            StationLighting.Apply(station.transform);
            NewGO("SessionMenu").AddComponent<SessionMenu>();

            // Global post/atmosphere for a cohesive, realistic look (safe on Quest/mobile).
            CinematicAtmosphere.Build(null, "Atmosphere");
            BuildReflectionProbe();
        }

        // ============================================================
        //  REFLECTIONS
        // ============================================================
        // One room-sized probe, rendered once at startup. Metallic materials (brass,
        // steel, glass) take their colour from what they REFLECT, so without a probe
        // every metal object renders nearly black apart from direct highlights. Only
        // the reflective few sample it - walls, drapes and books stay probe-free -
        // which keeps the per-pixel cost on the headset negligible.
        static GameObject NewGO(string name)
        {
            GameObject go = new GameObject(name);
            return go;
        }

        static void BuildReflectionProbe()
        {
            var go = new GameObject("GlobalReflectionProbe");
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.size = new Vector3(20f, 6f, 30f);
            probe.center = new Vector3(0f, 1.5f, -8f);
            probe.intensity = 0.75f;
            probe.importance = 1;
            probe.cullingMask = ~0;
        }

        // ============================================================
        //  EVIDENCE REGISTER (the case file, in journal order)
        // ============================================================
        static void RegisterEvidence(EvidenceManager em)
        {
            em.Register("letter",   "The Torn Letter",
                "Voss's farewell: 'Count what cannot fly, read where time died, shine violet light on honest wood, read the property seal.'");
            em.Register("painting", "Storm at Dawn",
                "The gallery painting. Three ravens against the rain.");
            em.Register("clock",    "The Frozen Clock",
                "Grandfather clock, stopped at 9:15. Nobody has wound it in weeks.");
            em.Register("uvnote",  "The Hidden Number",
                "Violet ink under the desk: a large 7. 'He counts in sevens.'");
            em.Register("musicbox", "Property Seal 02",
                "A property seal from the gallery, stamped 02. Two.");
            em.Register("ledger",   "The Forgery Ledger",
                "Ledger: copied receipts trace to Corvin. Adler logged the originals, not the copies.");
            em.Register("photo",    "The Photograph",
                "Boathouse photograph: Voss with Corvin, identified by his distinctive gallery badge.");
            em.Register("diary",    "The Last Diary Page",
                "'Midnight. The boathouse. If I do not come back, he knows the numbers too.'");
            em.Register("will",     "The Hidden Will",
                "Will: Voss removed Corvin as heir after discovering the forged receipts.");
        }
    }
}
