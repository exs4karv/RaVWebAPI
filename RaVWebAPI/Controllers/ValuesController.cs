using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using Honda.UK.AFRL.Tracing.Service;
using System.Configuration;
using System.Data.SqlClient;
using System.Data;
using Newtonsoft.Json;
using static RaVWebAPI.Auth.ApiSecurity;

namespace RaVWebAPI.Controllers
{
    
    public class ValuesController : ApiController
    {
        // GET api/values
        public IEnumerable<string> Get()
        {
            return new string[] { "value1", "value2" };
        }

        public class Entity
        {
            public string registrationNumber { get; set; }
            public string poolName { get; set; }
            public string status { get; set; }
        }

        public class Root
        {
            public List<Entity> entities { get; set; }
        }

        [BasicAuthentication]
        [HttpGet]
        // GET api/values/5
        public IHttpActionResult GetVRMs(string DealerCode,int DivisionId)
        {
            try
            {

                if (DivisionId != 10 && DivisionId != 20)
                {
                    return BadRequest("Wrong DivisionId");
                }

                string sRegNumURL = "";
           Log.WriteMessage("GetVRMs", ConfigurationManager.AppSettings["IsLoggingOn"].ToString().ToUpper() == "TRUE", "Getting DVLA Allocated VRMs: " + DealerCode ,Log.Category.Unknown
               , ConfigurationManager.AppSettings["TEXTLogFilePath"]);

            if (ConfigurationManager.AppSettings["Envi"] == "Test")
                {
                if(DealerCode == "DON342")
                      sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + " /00358";
                else if (DealerCode == "MAI100")
                    sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"]  + "/MAI100";
                else
                    sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"]  + "/AA00032";
                }
            else
            {
                String MVRISDealerCode="";
                if (DivisionId == 20)
                     MVRISDealerCode = GetCarMVRISDealerCode(DealerCode);
                else
                     MVRISDealerCode = DealerCode;

                sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/" + MVRISDealerCode;
            }

            sRegNumURL += "/pools/regnumbers?series=CURRENT&status=AVAILABLE";

            return getVRMs(sRegNumURL);

            }
            catch(Exception e)
            {
              return InternalServerError();
            }
           
        }

        private string StatusCode(object status400BadRequest, string v)
        {
            throw new NotImplementedException();
        }

        private IHttpActionResult getVRMs(string sRegNumURL)
        {
            DataSet ds = new DataSet();
            ds.Tables.Add("VRMs");
            ds.Tables[0].Columns.Add("VRM");


            var handler = new HttpClientHandler()
            {
                Proxy = new WebProxy(ConfigurationManager.AppSettings["Proxy"]),
                UseProxy = true
            };


            var client = new HttpClient(handler);
            client.DefaultRequestHeaders.Add("x-api-key", ConfigurationManager.AppSettings["apikey"]);
            client.DefaultRequestHeaders.Add("Authorization", GetDVLAToken());
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
            var response = client.GetAsync(sRegNumURL);
            response.Wait(); 
            if (response.IsCompleted && response.Result.IsSuccessStatusCode)
            {
                var responseBody = response.Result.Content.ReadAsStringAsync().Result;
                Root table = JsonConvert.DeserializeObject<Root>(responseBody.ToString());
              //  List<string> li = new List<string>();
                if (table != null)
                {
                    foreach (Entity objEntityele in table.entities)
                    {
                        DataRow row = ds.Tables[0].NewRow();
                        row["VRM"] = objEntityele.registrationNumber;
                        //row["Pool"] = objEntityele.poolName;
                        //row["Status"] = objEntityele.status;
                        ds.Tables[0].Rows.Add(row);
                       // li.Add(objEntityele.registrationNumber);
                    }
                }
                return Ok(JsonConvert.SerializeObject(ds, Formatting.None));
              }
            else
            {
                return  BadRequest(response.Result.Content.ReadAsStringAsync().Result.ToString());
            }
            
        }

        private string GetCarMVRISDealerCode(string strDealerCode)
        {
            var mvrisCode = string.Empty;
            using (SqlConnection con = new SqlConnection(ConfigurationManager.ConnectionStrings["AFRL"].ConnectionString))
            {
                using (SqlCommand cmd = new SqlCommand("dbo.spsCarMVRISDealerCode", con))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("DealerCode", SqlDbType.VarChar).Value = strDealerCode;
                    cmd.Parameters.Add("MVRISCode", SqlDbType.VarChar).Value = mvrisCode;
                    var mvriscParam = cmd.Parameters["MVRISCode"];
                    mvriscParam.DbType = DbType.String;
                    mvriscParam.Size = 5;
                    mvriscParam.Direction = ParameterDirection.Output;
                    con.Open();
                    cmd.ExecuteNonQuery();
                    mvrisCode = mvriscParam.Value.ToString();
                }
            }           

            return mvrisCode;
        }

        private string GetDVLAToken()
        {

            var handler = new HttpClientHandler()
            {
                Proxy = new WebProxy(ConfigurationManager.AppSettings["Proxy"]),
                UseProxy = true
            };

            var client = new HttpClient(handler);
           
            HttpContent content = new  StringContent("{\"userName\": \"" + ConfigurationManager.AppSettings["Authenticate_UserName"] + "\", \"password\": \"" + ConfigurationManager.AppSettings["Authenticate_Password"] + "\"}");

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
            var response = client.PostAsync(ConfigurationManager.AppSettings["Authenticate_URL"], content);
            response.Wait();
            if (response.IsCompleted && response.Result.IsSuccessStatusCode)
            {
                var responseBody = response.Result.Content.ReadAsStringAsync().Result;
                var token = responseBody.Split(':')[1];
                token = token.Substring(0, token.Length - 2); ;
                token = token.Substring(1);
                return token;
            }

            ////using (SqlConnection con = new SqlConnection(ConfigurationManager.ConnectionStrings["AFRL"].ConnectionString))
            ////{
            ////    using (SqlCommand cmd = new SqlCommand("select Token from tblDVLAToken with (nolock)", con))
            ////    {                    
            ////        con.Open();
            ////        return (string)cmd.ExecuteScalar();
            ////    }
            ////}
            return "";
        }

        private IHttpActionResult reserveVRM(string sReURL)
        {
            var handler = new HttpClientHandler()
            {
                Proxy = new WebProxy(ConfigurationManager.AppSettings["Proxy"]),
                UseProxy = true
            };

            var client = new HttpClient(handler);
            client.DefaultRequestHeaders.Add("x-api-key", ConfigurationManager.AppSettings["apikey"]);
            client.DefaultRequestHeaders.Add("Authorization", GetDVLAToken());
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
            var response = client.PostAsync(sReURL,null);
            response.Wait();
            
            if (response.IsCompleted && response.Result.IsSuccessStatusCode)
            {
                return Ok(response.Result.Content.ReadAsStringAsync().Result.ToString());
            }   
            else
            {
                return BadRequest(response.Result.Content.ReadAsStringAsync().Result.ToString());
            }
        }


        private IHttpActionResult releaseVRM(string sReURL)
        {
            var handler = new HttpClientHandler()
            {
                Proxy = new WebProxy(ConfigurationManager.AppSettings["Proxy"]),
                UseProxy = true
            };

            var client = new HttpClient(handler);
            client.DefaultRequestHeaders.Add("x-api-key", ConfigurationManager.AppSettings["apikey"]);
            client.DefaultRequestHeaders.Add("Authorization", GetDVLAToken());
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
            var response = client.DeleteAsync(sReURL);
            response.Wait();
            if (response.IsCompleted && response.Result.IsSuccessStatusCode)
            {
                return Ok(response.Result.Content.ReadAsStringAsync().Result.ToString());
            }
            else
            {
                return BadRequest(response.Result.Content.ReadAsStringAsync().Result.ToString());
            }            
        }

        [HttpPost]
        [Route("api/values/ReserveVRM")]
        // POST api/values
        public IHttpActionResult ReserveVRM(string Vin, string VRM,string DealerCode,int DivisionId)
        {
            try
            { 
                if(Vin is null || Vin == "null")
                    return BadRequest("Vin cannot be null");

                if (VRM is null || VRM == "null")
                    return BadRequest("VRM cannot be null");

                if (DealerCode is null || DealerCode == "null")
                    return BadRequest("DealerCode cannot be null");

                if (DivisionId != 10 && DivisionId != 20)
                {
                    return BadRequest("Wrong DivisionId");
                }

                string sRegNumURL = "";
                Log.WriteMessage("ReserveVRM", ConfigurationManager.AppSettings["IsLoggingOn"].ToString().ToUpper() == "TRUE", "Reservation: Vin:" + Vin + "-VRM:" + VRM + "-DealerCode:" + DealerCode, Log.Category.Unknown
                    , ConfigurationManager.AppSettings["TEXTLogFilePath"]);

                if (ConfigurationManager.AppSettings["Envi"] == "Test")
                {
                    if (DealerCode == "DON342")
                        sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + " /00358";
                    else if (DealerCode == "MAI100")
                        sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/MAI100";
                    else
                        sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/AA00032";
                }
                else
                {
                    String MVRISDealerCode = "";
                    if (DivisionId == 20)
                        MVRISDealerCode = GetCarMVRISDealerCode(DealerCode);
                    else
                        MVRISDealerCode = DealerCode;

                    sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/" + MVRISDealerCode;
                }

                sRegNumURL += "/regnumbers/reservations?vin=" + Vin + "&registrationNumber=" + VRM;

               return reserveVRM(sRegNumURL);

            }
            catch (Exception e)
            {
                return InternalServerError();
            }
        }

        // PUT api/values/5
        public void Put(int id, [FromBody]string value)
        {

        }

        // DELETE api/values/5
        [HttpDelete]
        [Route("api/values/ReleaseVRM")]
        public IHttpActionResult ReleaseVRM(string Vin, string VRM, string DealerCode, int DivisionId)
        {
            try
            {
                if (Vin is null || Vin == "null")
                    return BadRequest("Vin cannot be null");

                if (VRM is null || VRM == "null")
                    return BadRequest("VRM cannot be null");

                if (DealerCode is null || DealerCode == "null")
                    return BadRequest("DealerCode cannot be null");

                if (DivisionId != 10 && DivisionId != 20)
                {
                    return BadRequest("Wrong DivisionId");
                }


                string sRegNumURL = "";
                Log.WriteMessage("ReleaseVRM", ConfigurationManager.AppSettings["IsLoggingOn"].ToString().ToUpper() == "TRUE", "Release: Vin:" + Vin + "-VRM:" + VRM + "-DealerCode:" + DealerCode, Log.Category.Unknown
                    , ConfigurationManager.AppSettings["TEXTLogFilePath"]);

                if (ConfigurationManager.AppSettings["Envi"] == "Test")
                {
                    if (DealerCode == "DON342")
                        sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + " /00358";
                    else if (DealerCode == "MAI100")
                        sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/MAI100";
                    else
                        sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/AA00032";
                }
                else
                {
                    String MVRISDealerCode = "";
                    if (DivisionId == 20)
                        MVRISDealerCode = GetCarMVRISDealerCode(DealerCode);
                    else
                        MVRISDealerCode = DealerCode;

                    sRegNumURL = ConfigurationManager.AppSettings["RegisterNumber_URL"] + "/" + MVRISDealerCode;
                }

                sRegNumURL += "/regnumbers/reservations?vin=" + Vin + "&registrationNumber=" + VRM;

               return releaseVRM(sRegNumURL);
            }
            catch (Exception e)
            {
                return InternalServerError();
            }
        }
    }
}
