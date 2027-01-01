package studio.pulse

import android.accounts.Account
import android.content.*
import android.database.sqlite.*
import com.google.android.gms.auth.api.identity.*
import com.google.android.gms.common.api.Scope
import kotlinx.coroutines.tasks.await
import org.json.*
import java.net.*
import java.time.LocalDate

fun Context.file(name:String)=assets.open("$name.json").bufferedReader().use { it.readText() }
val Context.studio get()=Studio(file("studio"))
val Context.prefs get()=getSharedPreferences("pulse",0)
val Context.accounts get()=prefs.getStringSet("accounts",emptySet())!!.sorted()
fun Context.saved()=JSONArray(prefs.getString("widgets","[]")).objects().map { studio.clean(it.strings()) }
fun Context.config():Config {
    val raw=JSONObject(prefs.getString("config","{}")!!).strings()
    return studio.clean(raw)+raw.filterKeys { it=="Members" }
}
fun Context.key(c:Config,kind:String,dim:String)=JSONArray(accounts+listOf(c.getValue("Currency"),kind,dim)).toString()
class Cache(ctx:Context):SQLiteOpenHelper(ctx,"reports.db",null,2) {
    override fun onCreate(db:SQLiteDatabase)=db.execSQL("CREATE TABLE cache(k TEXT, chunk INTEGER, ts INTEGER, data TEXT, PRIMARY KEY(k,chunk))")
    override fun onUpgrade(db:SQLiteDatabase,a:Int,b:Int){ db.execSQL("DROP TABLE IF EXISTS cache");onCreate(db) }
    fun put(k:String,rows:List<Row>) {
        val db=writableDatabase
        val time=System.currentTimeMillis()
        db.beginTransaction()
        try {
            db.delete("cache","k=?",arrayOf(k))
            // Keep each result below Android CursorWindow limits.
            rows.chunked(128).ifEmpty { listOf(emptyList()) }.forEachIndexed { i,chunk->
                val data=JSONArray()
                chunk.forEach { r->data.put(JSONArray(listOf(r.day.toString(),r.publisher,r.app,r.name,r.micros,r.impressions,r.clicks,r.requests,r.matched,r.detail))) }
                db.execSQL("INSERT INTO cache VALUES(?,?,?,?)",arrayOf<Any>(k,i,time,data.toString()))
            }
            db.setTransactionSuccessful()
        } finally { db.endTransaction() }
    }
    fun read(k:String)=readableDatabase.rawQuery("SELECT ts,data FROM cache WHERE k=? ORDER BY chunk",arrayOf(k)).use { cursor->
        var time=0L
        val rows=mutableListOf<Row>()
        while(cursor.moveToNext()){
            time=cursor.getLong(0)
            val a=JSONArray(cursor.getString(1))
        rows+=(0 until a.length()).map { i->a.getJSONArray(i).run {
            Row(LocalDate.parse(getString(0)),getString(1),getString(2),getString(3),getLong(4),getLong(5),getLong(6),getLong(7),getLong(8),getString(9))
        }}
        }
        Snapshot(rows,time)
    }
}
data class Snapshot(val rows:List<Row>,val time:Long,val error:String="")
suspend fun Context.authorize(email:String):AuthorizationResult {
    val req=AuthorizationRequest.builder().setAccount(Account(email,"com.google"))
        .setRequestedScopes(listOf(Scope(READ_ADMOB))).build()
    return Identity.getAuthorizationClient(this).authorize(req).await()
}
class Api(private val token:String) {
    fun call(path:String,body:JSONObject?=null):String {
        val h=URL("https://admob.googleapis.com/v1/$path").openConnection() as HttpURLConnection
        try {
            h.connectTimeout=15000
            h.readTimeout=45000
            h.instanceFollowRedirects=false
            h.setRequestProperty("Authorization","Bearer $token")
            if(body!=null){
                h.doOutput=true
                h.setRequestProperty("Content-Type","application/json")
                h.outputStream.use { it.write(body.toString().toByteArray()) }
            }
            when(val code=h.responseCode){
                200 -> Unit
                401 -> error("AdMob rejected this session. Reconnect in Settings.")
                403 -> error("AdMob access denied. Check that the API is enabled and this account has publisher access.")
                else -> error("AdMob HTTP $code")
            }
            return h.inputStream.bufferedReader().use { it.readText() }
        } finally { h.disconnect() }
    }
    fun list(path:String,field:String):List<JSONObject> {
        val result=mutableListOf<JSONObject>()
        var page=""
        do {
            val response=JSONObject(call(path+page))
            result+=response.optJSONArray(field)?.objects().orEmpty()
            page=response.optString("nextPageToken").let { if(it.isBlank()) "" else "?pageToken="+URLEncoder.encode(it,"UTF-8") }
        } while(page.isNotEmpty())
        return result
    }
    fun report(pub:String,currency:String,kind:String,dim:String):List<Row> {
        val apps=list("$pub/apps","apps").associate { it.getString("appId") to it.getJSONObject("manualAppInfo").getString("displayName") }
        fun date(d:LocalDate)=JSONObject(mapOf("year" to d.year,"month" to d.monthValue,"day" to d.dayOfMonth))
        val spec=JSONObject().put("dateRange",JSONObject().put("startDate",date(today().minusDays(59))).put("endDate",date(today())))
            .put("timeZone",zone.id).put("localizationSettings",JSONObject().put("currencyCode",currency))
            .put("dimensions",JSONArray(listOf("DATE","APP")+listOfNotNull(dim.takeUnless { it=="None" })))
            .put("metrics",JSONArray(listOf("ESTIMATED_EARNINGS","IMPRESSIONS","CLICKS","AD_REQUESTS","MATCHED_REQUESTS")))
        val stream=JSONArray(call("$pub/${kind}Report:generate",JSONObject().put("reportSpec",spec))).objects()
        val footer=stream.last().getJSONObject("footer")
        check(footer.optLong("matchingRowCount",0)<=stream.count { it.has("row") }) { "Report truncated" }
        check((footer.optJSONArray("warnings")?.length()?:0)==0) { "AdMob report warning. Check date range or limits." }
        return stream.mapNotNull { it.optJSONObject("row") }.map { row->
            val d=row.getJSONObject("dimensionValues")
            val m=row.getJSONObject("metricValues")
            fun count(key:String)=m.optJSONObject(key)?.optLong("integerValue")?:0L
            val app=d.getJSONObject("APP").getString("value")
            Row(LocalDate.parse(d.getJSONObject("DATE").getString("value"),java.time.format.DateTimeFormatter.BASIC_ISO_DATE),
                pub,app,apps[app]?:app,m.optJSONObject("ESTIMATED_EARNINGS")?.optLong("microsValue")?:0L,
                count("IMPRESSIONS"),count("CLICKS"),count("AD_REQUESTS"),count("MATCHED_REQUESTS"),d.optJSONObject(dim)?.optString("value").orEmpty())
        }
    }
}
suspend fun Context.load(c:Config,kind:String="network",dim:String="None",sync:Boolean=false):Snapshot {
    if(accounts.isEmpty()) return Snapshot(sample(file("sample"),c.getValue("Currency")),0,"Sample data")
    val key=this.key(c,kind,dim)
    return Cache(this).use { db->
        if(!sync) return@use db.read(key)
        var who=""
        try {
            val publishers=linkedMapOf<String,Api>()
            for(email in accounts){
                who=email
                val api=Api(authorize(email).accessToken?:error("Reconnect in Settings"))
                api.list("accounts","account").forEach { publishers.putIfAbsent(it.getString("name"),api) }
            }
            who="AdMob"
            check(publishers.isNotEmpty()) { "No publishers found" }
            val rows=publishers.flatMap { (pub,api)->api.report(pub,c.getValue("Currency"),kind,dim) }
            check(key==this.key(c,kind,dim)) { "Account selection changed" }
            db.put(key,rows)
            db.read(key)
        } catch(e:Exception) {
            db.read(key).copy(error="$who · "+when(e){
                is com.google.android.gms.common.api.ApiException->authFailure(e)
                is java.io.IOException->"Offline"
                is IllegalStateException->e.message
                else->"Sync failed. Reconnect in Settings."
            })
        }
    }
}
