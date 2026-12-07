using System;
using System.Collections.Generic;
using System.Text;

namespace WW.Common
{
    public class AssertFalseException : Exception
    {

        public AssertFalseException():
            base("Execution reached unexpected point.")
        {
        }

        public AssertFalseException(string message) : base(message)
        {
        }
    }
}
