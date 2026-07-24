using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Data;
using Microsoft.Data.Sqlite;

namespace SOPMistakeProofing.DAL
{
    public static class SQLiteHelper
    {
        public static string ConStr = "";

        /// <summary>
        /// 初始化 SQLite 连接字符串（根目录下创建/使用本地数据库）
        /// </summary>
        /// <param name="dbFileName">数据库文件名，默认为 MeasureData.db</param>
        public static void Init(string dbFileName = "MeasureData.db")
        {
            if (!string.IsNullOrEmpty(ConStr))
            {
                return; // 已初始化
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string dbPath = Path.Combine(baseDir, dbFileName);

            bool needCreate = !File.Exists(dbPath);

            ConStr = $"Data Source={dbPath};Pooling=True";

            if (needCreate)
            {
                // 首次打开连接时由Microsoft.Data.Sqlite创建物理文件。
                using (var connection = new SqliteConnection(ConStr))
                {
                    connection.Open();
                }

                // 初始化基础表结构
                CreateSchema();
            }
        }

        /// <summary>
        /// 创建默认表结构（测量结果表 + 日志表）
        /// </summary>
        private static void CreateSchema()
        {
            try
            {
                string sqlMeasure = @"CREATE TABLE IF NOT EXISTS MeasureResult (
                                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                        Time TEXT NOT NULL,
                                        Recipe TEXT,
                                        BatteryLength REAL,
                                        BatteryWidth REAL,
                                        BatteryThick REAL,
                                        TabsGap REAL,
                                        PositiveTabSpace REAL,
                                        NegativeTabSpace REAL,
                                        TabsAngle REAL,
                                        TabGlue1 REAL,
                                        TabGlue2 REAL,
                                        TabGlue3 REAL,
                                        TabGlue4 REAL
                                    );";

                Update(sqlMeasure);

                string sqlLog = @"CREATE TABLE IF NOT EXISTS SysLog (
                                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                        LogTime TEXT NOT NULL,
                                        LogInfo TEXT,
                                        User TEXT,
                                        LogType INTEGER
                                    );";

                Update(sqlLog);
            }
            catch (Exception ex)
            {
                WriteLog("CreateSchema error: " + ex.Message);
            }
        }

        /// <summary>
        /// 执行增删改
        /// </summary>
        /// <param name="sql">SQL语句</param>
        /// <param name="param">参数</param>
        /// <returns></returns>
        public static int Update(string sql)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            try
            {
                DBConnection.Open();
                return cmd.ExecuteNonQuery();
            }
          catch (Exception ex)
            {
                LogHelper.Error("Update-" + sql, ex);
                return -1;
                //throw ex;
            }
            finally
            {
                DBConnection.Close();
            }
        }
        /// <summary>
        /// 获取单一结果
        /// </summary>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static object GetSingleResult(string sql)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            try
            {
                DBConnection.Open();
                return cmd.ExecuteScalar();
            }
            catch (Exception ex)
            {

                throw ex;
            }
            finally
            {
                DBConnection.Close();
            }
        }
        /// <summary>
        /// 返回结果集
        /// </summary>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static SqliteDataReader GetReader(string sql)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            try
            {
                DBConnection.Open();
                return cmd.ExecuteReader(CommandBehavior.CloseConnection);
            }
            catch (Exception ex)
            {
                DBConnection.Close();
                throw ex;
            }
        }
        /// <summary>
        /// 返回数据集
        /// </summary>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static DataSet GetDataSet(string sql)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            DataSet ds = new DataSet();
            try
            {
                DBConnection.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    var table = new DataTable("Table");
                    table.Load(reader);
                    ds.Tables.Add(table);
                }

                return ds;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                DBConnection.Close();
            }
        }


        #region 启用事务执行多条SQL语句
        /// <summary>
        /// 启用事务执行多条SQL语句
        /// </summary>
        /// <param name="sqlList"></param>
        /// <returns></returns>
        public static bool UpdateByTran(List<string> sqlList)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand();
            cmd.Connection = DBConnection;
            try
            {
                DBConnection.Open();
                cmd.Transaction = DBConnection.BeginTransaction();//开启事务
                foreach (string itemsql in sqlList)
                {
                    cmd.CommandText = itemsql;
                    cmd.ExecuteNonQuery();
                }
                cmd.Transaction.Commit();//提交事务
                return true;
            }
            catch (Exception ex)
            {
                if (cmd.Transaction != null)
                    cmd.Transaction.Rollback();//回滚事务
                throw new Exception("调用事务方法时出现错误：" + ex.Message);
            }
            finally
            {
                if (cmd.Transaction != null)
                    cmd.Transaction = null;//清空事务
                DBConnection.Close();

            }
        }
        #endregion

        #region 错误信息写入日志
        /// <summary>
        /// 将错误信息写入日志文件
        /// </summary>
        /// <param name="msg"></param>
        private static void WriteLog(string msg)
        {
            FileStream fs = new FileStream("Log.text", FileMode.Append);
            StreamWriter sw = new StreamWriter(fs);
            sw.WriteLine("[{0}]  错误信息：{1}", DateTime.Now.ToString(), msg);
            sw.Close();
            fs.Close();
        }
        #endregion

        #region 执行带参数的SQL语句
        /// <summary>
        /// 执行增删改
        /// </summary>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static int Update(string sql, SqliteParameter[] param)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            try
            {
                DBConnection.Open();
                cmd.Parameters.AddRange(param);//添加参数
                return cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                WriteLog("执行Update(string sql)方法发生错误，错误日志：" + ex.Message);
                throw;
            }
            finally
            {
                DBConnection.Close();
            }
        }
        /// <summary>
        /// 返回单一结果
        /// </summary>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static object GetSingleResult(string sql, SqliteParameter[] param)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            try
            {
                DBConnection.Open();
                cmd.Parameters.AddRange(param);//添加参数
                return cmd.ExecuteScalar();
            }
            catch (Exception ex)
            {
                WriteLog("执行GetSingleResult(string sql)方法发生错误，错误日志：" + ex.Message);
                throw;
            }
            finally
            {
                DBConnection.Close();
            }
        }
        /// <summary>
        /// 返回数据集
        /// </summary>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static SqliteDataReader GetReader(string sql, SqliteParameter[] param)
        {
            SqliteConnection DBConnection = new SqliteConnection(ConStr);
            SqliteCommand cmd = new SqliteCommand(sql, DBConnection);
            try
            {
                DBConnection.Open();
                cmd.Parameters.AddRange(param);
                return cmd.ExecuteReader(CommandBehavior.CloseConnection);
            }
            catch (Exception ex)
            {
                WriteLog("执行GetReader(string sql)方法发生错误，错误日志：" + ex.Message);
                DBConnection.Close();
                throw ex;
            }

        }
        #endregion

        public static void Log(string info,int type,string user)
        {
            string sql = "Insert into SysLog(LogTime,LogInfo,User,LogType) values('{0}','{1}','{2}',{3})";

            sql = string.Format(sql, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), info,user,type);

            SQLiteHelper.Update(sql);
        }
    }
}
