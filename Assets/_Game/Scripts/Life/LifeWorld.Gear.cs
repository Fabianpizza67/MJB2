namespace CityGame.Life
{
    /// <summary>Police gear from the locker: handed out when the work starts, handed in when it stops, and taken back when somebody just disappears.</summary>
    public sealed partial class LifeWorld
    {
        private string WhyNoJob(long owner, JobDef job)
        {
            return null;
        }

        private string StartGear(LifePlayer player, JobDef job)
        {
            return null;
        }

        private string EndGear(LifePlayer player)
        {
            return null;
        }

        private void LostGear(LifePlayer player)
        {
        }

        public bool IsDetained(long owner)
        {
            return false;
        }
    }
}
