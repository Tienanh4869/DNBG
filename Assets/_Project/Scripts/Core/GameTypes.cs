using UnityEngine;

namespace DeathNoteBR.Core
{
    public enum PlayerRole : byte
    {
        Unassigned = 0,
        Human = 1,
        NoteUser = 2
    }

    public enum MatchPhase : byte
    {
        Lobby = 0,
        RoleAssignment = 1,
        Playing = 2,
        Ended = 3
    }

    public enum WinTeam : byte
    {
        None = 0,
        Humans = 1,
        NoteUsers = 2
    }

    public enum BotBehaviorMode : byte
    {
        Normal = 0,
        StandStill = 1,
        PatrolOnly = 2
    }

    /// <summary>
    /// Shared gameplay balance constants and configuration for Phase 1 MVP.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "DeathNoteBR/Match Config")]
    public class MatchConfig : ScriptableObject
    {
        [Header("Match Rules")]
        [Min(1)] public int minPlayersToStart = 1;
        [Min(2)] public int targetMatchPlayers = 10;
        public bool fillEmptySlotsWithBots = true;
        public BotBehaviorMode botBehavior = BotBehaviorMode.Normal;
        [Min(1)] public int noteUserCount = 5;
        public float roleRevealSeconds = 3f;
        public float matchDurationSeconds = 300f;

        [Header("Nameplate & LoS")]
        public float nameplateBaseRange = 18f;
        public float shinigamiEyesRange = 35f;
        public float nameplateCheckInterval = 0.1f;

        [Header("Notebook")]
        public float notebookHeartbeatDelay = 3f;
        public float penScratchAudioRadius = 8f;
    }
}
