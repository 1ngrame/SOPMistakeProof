using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SOPMistakeProofing.DAL
{
    public class OperationResult
    {
        //操作成功标识
        public bool IsSuccess { get; set; } = false;

        //返回的错误信息
        public string ErrorMsg { get; set; } = "";

        public OperationResult(bool isSuccess,string msg)
        {
            IsSuccess = isSuccess;
            ErrorMsg = msg;
        }
    }
}
