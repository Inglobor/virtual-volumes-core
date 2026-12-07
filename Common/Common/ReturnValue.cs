using System;
using System.Collections.Generic;
using System.Text;

namespace WW.Common
{
    #warning TODO: This should be called "result"
    public class ReturnValue
    {
        public static ReturnValue Good => new ReturnValue() { Result = true };
        public static ReturnValue Default => new ReturnValue() { Result = false };

        public bool Result { get; set; }
        public UInt32 ErrorCode { get; set; }
        public string Message { get; set; }

        public ReturnValue(bool result = true, string? message = null)
        {
            Result = result;
            Message = message ?? String.Empty;
        }
    }
}
