using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace SOPMistakeProofing.DAL
{
	public static class XmlHelper
	{
		#region XML文件读写
		/// <summary>
		/// 从 XML 中读取指定类型的对象
		/// </summary>
		/// <typeparam name="T">类型</typeparam>
		/// <param name="path">路径</param>
		/// <returns>对象</returns>
		public static T LoadObjFromXml<T>(string path)
		{
			try
			{
				var serializer = new XmlSerializer(typeof(T));
				using (var fileStream = new FileStream(path, FileMode.Open))
				{
					var obj = (T)serializer.Deserialize(fileStream);
					return obj;
				}
			}
			catch
			{
				return default;
			}
		}

		/// <summary>
		/// 把对象保存到 XML 文件里
		/// </summary>
		/// <typeparam name="T">类型</typeparam>
		/// <param name="obj">对象</param>
		/// <param name="path">路径</param>
		public static void SaveObjToXml<T>(T obj, string path)
		{
			try
			{
				XmlSerializer serializer = new XmlSerializer(typeof(T));
				StreamWriter writer = new StreamWriter(path);
				serializer.Serialize(writer, obj);
				writer.Close();
			}
			catch
			{ }
		}
		public static T LoadObjFromJson<T>(string path)
		{
			try
			{
				string jsonString = File.ReadAllText(path);
				var obj = (T)JsonConvert.DeserializeObject<T>(jsonString);
				return obj;
			}
			catch
			{
				return default;
			}
		}


		public static void SaveObjToJson<T>(T obj, string path)
		{
			try
			{
				string jsonString = JsonConvert.SerializeObject(obj);
				File.WriteAllText(path, jsonString);
			}
			catch
			{ }
		}
		#endregion
	}
}
