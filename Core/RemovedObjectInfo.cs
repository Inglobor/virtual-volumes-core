namespace WW.VV.Core
{
    public record struct RemovedObjectInfo(ulong ID, ulong? ParentID)
    {
        public ulong ID { get; } = ID;
        public ulong? ParentID { get; } = ParentID;

        public override int GetHashCode()
        {
            return HashCode.Combine(ID, ParentID.GetValueOrDefault(0));
        }

        //public override bool Equals(object? obj)
        //{
        //    if (obj is RemovedObjectInfo info)
        //    {
        //        return Equals(info);
        //    }

        //    return false;
        //}

        public bool Equals(RemovedObjectInfo other)
        {
            if (other.ID != ID)
            {
                return false;
            }

            if (other.ParentID.HasValue != ParentID.HasValue)
            {
                return false;
            }

            if (other.ParentID.GetValueOrDefault(0) != ParentID.GetValueOrDefault(0))
            {
                return false;
            }

            return true;
        }
    }
}