using System;

namespace PositiveBatch
{
    public class ActionFailedException : Exception
    {
        public ActionFailedException()
            : base("Failed")
        {
        }
    }
}
