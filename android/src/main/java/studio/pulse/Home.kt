package studio.pulse

import android.content.*
import androidx.compose.ui.unit.*
import androidx.compose.ui.graphics.toArgb
import androidx.glance.*
import androidx.glance.action.*
import androidx.glance.appwidget.*
import androidx.glance.appwidget.action.*
import androidx.glance.layout.*
import androidx.glance.text.*
import androidx.glance.unit.ColorProvider
import androidx.work.*
import kotlinx.coroutines.*
import java.util.concurrent.TimeUnit

class Receiver:GlanceAppWidgetReceiver(){override val glanceAppWidget=Home()}
fun Context.slot(id:GlanceId)="slot"+GlanceAppWidgetManager(this).getAppWidgetId(id)
class Next:ActionCallback {
    override suspend fun onAction(context:Context,glanceId:GlanceId,parameters:ActionParameters){
        val key=context.slot(glanceId)
        context.prefs.edit().putInt(key,(context.prefs.getInt(key,0)+1)%context.saved().size.coerceAtLeast(1)).apply()
        Home().update(context,glanceId)
    }
}
class Home:GlanceAppWidget(){
    override val sizeMode=SizeMode.Exact
    override suspend fun provideGlance(context:Context,id:GlanceId){
        val index=context.prefs.getInt(context.slot(id),0)
        val c=context.saved().getOrNull(index)?:context.config()
        val data=withContext(Dispatchers.IO){context.load(c)}
        val r=Report(data.rows,c)
        val ink=ColorProvider(if(c["Text"]=="Auto")androidx.compose.ui.graphics.Color.White else c.color("Text"))
        val style=TextStyle(color=ink)
        val accent=TextStyle(color=ColorProvider(c.color("Accent")))
        val launch=Intent(context,Main::class.java).putExtra("slot",index)
        val lines=mutableListOf<String>()
        if(c["Privacy"]!="On")for(part in c.components())when(part){
            "Earnings"->lines+=c.money(r.amount)
            "Growth"->if(r.change!="")lines+=r.change
            "Top apps"->r.ranked.take(c.getValue("Count").toInt()).forEachIndexed { i,rows->
                lines+=c.money(rows.total())+"   "+if(c["Names"]=="On")rows.first().name else "#${i+1}"
            }
            "Chart"->lines+="@chart"
            "Goal"->lines+="${c["Cycle"]} goal   %.0f%%".format(100*r.progress)
            "Metrics"->r.metrics.forEach { (k,v)->lines+="$k   $v" }
        } else lines+="••••"
        val chart=if("@chart" in lines)ImageProvider(chartBitmap(r)) else null
        val demo=context.accounts.isEmpty()
        val stamp=if(data.time>0L)java.text.SimpleDateFormat("MMM d HH:mm",java.util.Locale.getDefault()).format(java.util.Date(data.time)) else ""
        val background=when(c["Background"]){
            "OLED"->androidx.compose.ui.graphics.Color.Black
            "Glass"->c.color("Surface").copy(alpha=.8f)
            else->c.color("Surface")
        }
        val budget=c.getValue("Spacing").toInt()
        provideContent {
            val height=LocalSize.current.height.value
            Column(GlanceModifier.fillMaxSize().background(background).cornerRadius(22.dp).padding(12.dp)){
                Row(verticalAlignment=Alignment.CenterVertically){
                    Text(if(demo)"Sample · ${c["Period"]}" else "${c["Period"]} · $stamp",GlanceModifier.defaultWeight().clickable(actionStartActivity(launch)),style,maxLines=1)
                    Text("↻",GlanceModifier.clickable(actionRunCallback<Next>()).padding(horizontal=8.dp),accent)
                }
                Column(GlanceModifier.fillMaxSize().clickable(actionStartActivity(launch))){
                    if(data.time==0L&&!demo)Text("Open Pulse to refresh",style=style)
                    else lines.take(((height-56)/(19+budget)).toInt().coerceAtLeast(1)).forEachIndexed { i,line->
                        if(line=="@chart"&&chart!=null)Image(chart,"Earnings trend",GlanceModifier.fillMaxWidth().height(23.dp),contentScale=ContentScale.FillBounds)
                        else Text(line,modifier=GlanceModifier.padding(bottom=(budget/2).dp),style=when {
                            i==0&&c.components().firstOrNull()=="Earnings"->TextStyle(color=ink,fontWeight=FontWeight.Bold,fontSize=if(line.length>11)16.sp else c.getValue("Size").toInt().coerceAtMost(27).sp)
                            line==r.change->TextStyle(color=ColorProvider(c.color(if(r.amount<r.previous)"Loss" else "Gain")))
                            else->style
                        },maxLines=1)
                    }
                }
            }
        }
    }
}
suspend fun Context.refreshWidgets()=Home().updateAll(this)
fun Context.schedule(){
    val interval=(saved()+listOf(config())).minOf { it.getValue("Refresh").toLong() }
    val job=PeriodicWorkRequestBuilder<Refresh>(interval,TimeUnit.MINUTES)
        .setConstraints(androidx.work.Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build()).build()
    WorkManager.getInstance(this).enqueueUniquePeriodicWork("reports",ExistingPeriodicWorkPolicy.UPDATE,job)
}
class Refresh(val ctx:Context,p:WorkerParameters):CoroutineWorker(ctx,p){
    override suspend fun doWork():Result=withContext(Dispatchers.IO){
        val statuses=(ctx.saved()+listOf(ctx.config())).distinctBy { it["Currency"] }.map { ctx.load(it,sync=true) }
        ctx.refreshWidgets()
        if(ctx.accounts.isNotEmpty()&&statuses.any { it.error!="" })Result.retry() else Result.success()
    }
}

private fun chartBitmap(report:Report):android.graphics.Bitmap {
    val c=report.c
    val color=c.color("Chart color").toArgb()
    val bitmap=android.graphics.Bitmap.createBitmap(600,100,android.graphics.Bitmap.Config.ARGB_8888)
    val canvas=android.graphics.Canvas(bitmap)
    val pen=android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG)
    pen.color=color
    pen.strokeWidth=c.getValue("Thickness").toFloat()*2
    pen.strokeCap=android.graphics.Paint.Cap.ROUND
    pen.strokeJoin=android.graphics.Paint.Join.ROUND
    val path=android.graphics.Path()
    val step=600f/report.trend.size
    val max=report.trend.max().coerceAtLeast(.01)
    report.trend.forEachIndexed { i,v->
        val x=(i+.5f)*step
        val y=94f-88f*(v/max).toFloat().coerceIn(0f,1f)
        if(c["Type"]=="Bars")canvas.drawRoundRect(x-.36f*step,y,x+.36f*step,100f,4f,4f,pen)
        else if(i==0)path.moveTo(x,y) else path.lineTo(x,y)
    }
    if(c["Type"]=="Line"){
        pen.style=android.graphics.Paint.Style.STROKE
        canvas.drawPath(path,pen)
        if(c["Fill"]=="On"){
            path.lineTo(600-step/2,100f)
            path.lineTo(step/2,100f)
            path.close()
            pen.shader=android.graphics.LinearGradient(0f,0f,0f,100f,color,android.graphics.Color.TRANSPARENT,android.graphics.Shader.TileMode.CLAMP)
            pen.style=android.graphics.Paint.Style.FILL
            canvas.drawPath(path,pen)
        }
    }
    return bitmap
}
