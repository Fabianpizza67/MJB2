namespace CityGame.Voice
{
    /// <summary>A player this account muted for voice, with the character name known at that moment.</summary>
    public class VoiceMuteRow
    {
        public long mutedAccountId;
        public string name = string.Empty;
    }
}
