package studio.pulse

import org.json.*
import java.time.*
import java.text.NumberFormat
import java.util.Currency
import java.util.Locale
import kotlin.math.abs

typealias Config = Map<String,String>
val pages=listOf("Overview","Apps","Reports","Widgets","Settings")
val parts=listOf("Earnings","Growth","Chart","Top apps","Metrics","Goal")
val zone=ZoneId.of("America/Los_Angeles")
fun today()=LocalDate.now(zone)
fun JSONArray.objects()=(0 until length()).map { getJSONObject(it) }
fun JSONObject.strings()=keys().asSequence().associateWith { getString(it) }
class Studio(raw:String) {
    private val data=JSONObject(raw)
    val templates=data.getJSONObject("templates").strings()
    val groups=data.getJSONObject("groups").run {
        keys().asSequence().associateWith { group ->
            val obj=getJSONObject(group)
            obj.keys().asSequence().associateWith { key ->
                val a=obj.getJSONArray(key)
                (0 until a.length()).map { a.getString(it) }
            }
        }
    }
    val options=groups.values.flatMap { it.entries }.associate { it.toPair() }+
        ("Family" to listOf("Medium","Small","Large"))
    fun template(name:String)=options.mapValues { it.value.first() }+mapOf(
        "Template" to name,"Name" to name,"Parts" to templates.getValue(name),
        "Background" to if(name in listOf("Glass","OLED")) name else "System")
    fun clean(input:Config):Config {
        val base=template(input["Template"]?.takeIf { it in templates }?:"Overview")
        return base.mapValues { (key,value) ->
            val s=input[key]?:value
            when(key) {
                "Parts" -> s.split(",").filter { it in parts }.distinct().joinToString(",")
                "Account","App","Name" -> s.take(256).ifBlank { value }
                "Target" -> s.toIntOrNull()?.takeIf { it>0 }?.toString()?:value
                else -> if(s in options[key].orEmpty()) s else value
            }
        }
    }
}
fun Config.components()=getValue("Parts").split(",").filter { it in parts }
data class Row(val day:LocalDate,val publisher:String,val app:String,val name:String,
    val micros:Long,val impressions:Long,val clicks:Long,val requests:Long,val matched:Long,
    val detail:String="")
fun List<Row>.total()=sumOf { it.micros }/1e6
fun ratio(a:Number,b:Number)=if(b.toDouble()==0.0) "—" else "%.2f%%".format(a.toDouble()*100/b.toDouble())
fun Config.money(v:Double):String {
    if(get("Privacy")=="On") return "••••"
    val scale=if(get("Compact")=="On") listOf(1e9,1e6,1e3).firstOrNull { abs(v)>=it }?:1.0 else 1.0
    return NumberFormat.getCurrencyInstance(Locale.US).apply {
        currency=Currency.getInstance(this@money["Currency"])
        maximumFractionDigits=getValue("Decimals").toInt()
        minimumFractionDigits=maximumFractionDigits
    }.format(v/scale)+when(scale){1e9->"B";1e6->"M";1e3->"K";else->""}
}
class Report(rows:List<Row>,val c:Config,val now:LocalDate=today(),range:Pair<LocalDate,LocalDate>?=null) {
    private val filtered=rows.filter { (c["Account"]=="All"||c["Account"]==it.publisher) &&
        (c["App"]=="All"||c["App"]==it.app||it.app in c["Members"].orEmpty().split("|")) }
    val end=range?.second?:if(c["Period"]=="Yesterday") now.minusDays(1) else now
    val start=range?.first?:when(c["Period"]){
        "Month"->end.withDayOfMonth(1)
        "30 days"->end.minusDays(29)
        "7 days"->end.minusDays(6)
        else->end
    }
    val days=end.toEpochDay()-start.toEpochDay()+1
    val current=filtered.filter { it.day in start..end }
    val amount=current.total()
    val previous=filtered.filter { it.day>=start.minusDays(days)&&it.day<start }.total()
    val change=when {
        c["Privacy"]=="On"||c["Comparison"]=="Off"->""
        c["Comparison"]=="Absolute"->c.money(amount-previous)
        previous==0.0->"—"
        else->"%+.1f%%".format(100*(amount-previous)/previous)
    }
    val window=when(c["Trend window"]){ "7 days"->7L; "30 days"->30L; else->days.coerceAtLeast(7) }
    val trend=(window-1 downTo 0L).map { ago-> filtered.filter { it.day==end.minusDays(ago) }.total() }
    val ranked=current.groupBy { it.app }.values.sortedByDescending { group ->
        group.sumOf { when(c["Rank by"]){ "Clicks"->it.clicks; "Impressions"->it.impressions; else->it.micros } }
    }
    val progress=filtered.filter { it.day in (if(c["Cycle"]=="Daily") end else end.withDayOfMonth(1))..end }.total()/c.getValue("Target").toDouble()
    val impressions=current.sumOf { it.impressions }
    val clicks=current.sumOf { it.clicks }
    val requests=current.sumOf { it.requests }
    val matched=current.sumOf { it.matched }
    val metrics=mapOf("Impressions" to "$impressions","Clicks" to "$clicks","CTR" to ratio(clicks,impressions),
        "eCPM" to if(impressions>0)c.money(amount*1000/impressions) else "—",
        "Requests" to "$requests","Match rate" to ratio(matched,requests),"Show rate" to ratio(impressions,matched))
}
fun sample(raw:String,currency:String):List<Row> {
    val apps=JSONArray(raw)
    val factor=mapOf("EUR" to .92,"GBP" to .79,"JPY" to 150.0,"CAD" to 1.36,"INR" to 83.0)[currency]?:1.0
    return (0..59).flatMap { d -> (0 until apps.length()).map { i->
        val a=apps.getJSONArray(i)
        val n=when(d){0->1.0;1->.845;else->.35+((d*79+i*7)%59)*.01}
        Row(today().minusDays(d.toLong()),a.getString(0),a.getString(1),a.getString(1),
            (a.getLong(2)*factor*n).toLong(),(20400*n).toLong(),(420*n).toLong(),(32000*n).toLong(),(28000*n).toLong(),listOf("US","GB","JP")[i])
    }}
}
