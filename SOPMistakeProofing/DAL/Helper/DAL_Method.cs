using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using System.Threading.Tasks;

namespace SOPMistakeProofing.DAL
{
    public static class DAL_Method
    {
        /// <summary>
        /// 保留最近多少天的图片
        /// </summary>
        /// <param name="dirPath">图片目标文件夹</param>
        /// <param name="days">保留天数</param>
        /// <remarks>
        /// dirPath为上层文件夹，子文件夹命名为日期方式进行保存
        /// 比如 dirPath 为NG文件夹，子文件夹1：2022-02-01；子文件夹2：2022-02-02以此类推....
        /// </remarks>
        public static void SavePicDays(string dirPath,int days)
        {
            //如果不存在改文件夹路径，跳出
            if (!System.IO.Directory.Exists(dirPath))
            {
                return;
            }

            DirectoryInfo dir = new DirectoryInfo(dirPath + "\\");
            //不是目录
            if (dir == null) return;

            //获取目标文件夹下的子文件夹
            FileSystemInfo[] files = dir.GetFileSystemInfos();
            List<string> strDate = new List<string>();
            for (int i = 0; i < files.Length; i++)
            {
                //子文件夹以日期命名
                string str1 = files[i].Name;
                DateTime dt1;
                try
                {
                    dt1 = Convert.ToDateTime(str1);
                }
                catch (Exception)
                {
                    continue;
                }

                //当前日期
                DateTime dt2 = Convert.ToDateTime(DateTime.Now.ToString("yyyy-MM-dd"));
                TimeSpan ts = dt2.Subtract(dt1);

                //大于设定天数，删除该文件夹
                if (ts.Days >= days)
                {
                    Directory.Delete(files[i].FullName, true);
                }
            }
        }

        /// <summary>
        ///  深拷贝-类--不适合Bitmap类
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="obj"></param>
        /// <returns></returns>
        public static T DeepCopy<T>(T obj)
        {
            //如果是字符串或值类型则直接返回
            if (obj is string || obj.GetType().IsValueType) return obj;
            object retval = Activator.CreateInstance(obj.GetType());
            FieldInfo[] fields = obj.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            foreach (FieldInfo field in fields)
            {
                try { field.SetValue(retval, DeepCopy(field.GetValue(obj))); }
                catch { }
            }
            return (T)retval;
        }

        /// <summary>
        /// 不好用 
        /// </summary>
        /// <param name="bitmap"></param>
        /// <returns></returns>
        public static Bitmap Bitmap_DeepClone(Bitmap bitmap)
        {
            Bitmap dstBitmap = null;
            using (MemoryStream mStream = new MemoryStream())
            {
                BinaryFormatter bf = new BinaryFormatter();
                bf.Serialize(mStream, bitmap);
                mStream.Seek(0, SeekOrigin.Begin);//指定当前流的位置为流的开头。
                dstBitmap = (Bitmap)bf.Deserialize(mStream);
                mStream.Close();
            }
            return dstBitmap;
        }

        /// <summary>
        /// Bitmap转String
        /// </summary>
        /// <param name="bitmap"></param>
        /// <returns></returns>
        public static string Bitmap2Base64String(Bitmap bitmap)
        {
            try
            {
                //Bitmap rowImg = bitmap.Clone() as Bitmap;
                using (MemoryStream memstreams = new MemoryStream())
                {
                    bitmap.Save(memstreams, System.Drawing.Imaging.ImageFormat.Jpeg);
                    byte[] bytes = memstreams.GetBuffer();
                    memstreams.Close();
                    memstreams.Dispose();
                    string base64 = Convert.ToBase64String(bytes);
                    return base64;
                }
            }
            catch (Exception ex)
            {
                LogHelper.Error("Bitmap2Base64String", ex);
                return string.Empty;
            }

        }

        public static Bitmap Base64String2Bitmap(string base64)
        {
            try
            {
                byte[] bytes = Convert.FromBase64String(base64);
                MemoryStream memstream = new MemoryStream(bytes);
                Bitmap bmp = new Bitmap(memstream);
                //memstream.Close();
                //memstream.Dispose();
                return bmp;
            }
            catch (Exception ex)
            {
                throw new Exception("转图像失败-Base64String2Bitmap" + ex.Message);
            }
        }
    }
}
