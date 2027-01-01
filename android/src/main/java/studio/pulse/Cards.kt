package studio.pulse

import androidx.compose.runtime.*
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.text.font.*
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import kotlin.math.*

fun Config.color(key:String)=Color(android.graphics.Color.parseColor(getValue(key).let { if(it=="Accent")getValue("Accent") else it }))
@Composable fun Panel(content:@Composable ColumnScope.()->Unit) {
    Column(Modifier.fillMaxWidth().clip(RoundedCornerShape(22.dp)).background(MaterialTheme.colorScheme.surface)
        .padding(horizontal=16.dp,vertical=12.dp),verticalArrangement=Arrangement.spacedBy(6.dp),content=content)
}
@Composable fun Heading(s:String)=Text(s.uppercase(),style=MaterialTheme.typography.labelMedium,
    color=MaterialTheme.colorScheme.primary,letterSpacing=1.4.sp,modifier=Modifier.padding(start=6.dp,top=8.dp))
@Composable fun PairLine(label:String,value:String,modifier:Modifier=Modifier) {
    Row(modifier.fillMaxWidth().padding(vertical=5.dp),verticalAlignment=Alignment.CenterVertically) {
        Text(label,Modifier.weight(1f),maxLines=1,overflow=TextOverflow.Ellipsis)
        Text(value,fontWeight=FontWeight.SemiBold,maxLines=1,modifier=Modifier.fillMaxWidth(.46f),textAlign=androidx.compose.ui.text.style.TextAlign.End,overflow=TextOverflow.Ellipsis)
    }
}
@Composable fun ChartView(r:Report) {
    val c=r.c
    val ink=c.color("Chart color")
    val values=r.trend
    Canvas(Modifier.fillMaxWidth().height(if(c["Density"]=="Compact")40.dp else 78.dp).padding(vertical=5.dp)) {
        val step=size.width/values.size
        val top=max(.01,values.max())
        val path=Path()
        values.forEachIndexed { i,v->
            val x=(i+.5f)*step
            val y=size.height*(1-(v/top).toFloat().coerceIn(0f,1f))
            if(c["Type"]=="Bars") drawRoundRect(ink,Offset(x-step*.35f,y),Size(step*.7f,size.height-y),CornerRadius(4f))
            else if(i==0) path.moveTo(x,y) else path.lineTo(x,y)
        }
        if(c["Type"]=="Line"){
            drawPath(path,ink,style=Stroke(c.getValue("Thickness").toFloat().dp.toPx(),cap=StrokeCap.Round,join=StrokeJoin.Round))
            if(c["Fill"]=="On"){
                path.lineTo(size.width-step/2,size.height)
                path.lineTo(step/2,size.height)
                path.close()
                drawPath(path,Brush.verticalGradient(listOf(ink.copy(.35f),Color.Transparent)))
            }
        }
    }
    if(c["Labels"]=="On") PairLine(r.end.minusDays(values.size-1L).toString(),r.end.toString())
}
@Composable fun Preview(r:Report,full:Boolean=false) {
    val c=r.c
    val accent=c.color("Accent")
    val surface=c.color("Surface")
    val system=c["Background"]=="System"
    val base=when(c["Background"]){
        "System"->MaterialTheme.colorScheme.surface
        "OLED"->Color.Black
        "Glass"->surface.copy(.82f)
        else->surface
    }
    val ink=if(c["Text"]!="Auto")c.color("Text") else if(system)MaterialTheme.colorScheme.onSurface else Color.White
    val bg=Brush.linearGradient(listOf(base,if(c["Background"]=="Gradient")lerp(surface,accent,.52f) else base))
    val hidden=c["Privacy"]=="On"
    CompositionLocalProvider(LocalContentColor provides ink){
        Column(Modifier.widthIn(max=if(!full&&c["Family"]=="Small")210.dp else 720.dp)
            .fillMaxWidth().clip(RoundedCornerShape(26.dp)).background(bg).padding(if(c["Density"]=="Compact")12.dp else 20.dp),
            verticalArrangement=Arrangement.spacedBy(c.getValue("Spacing").toInt().dp),
            horizontalAlignment=when(c["Alignment"]){"Center"->Alignment.CenterHorizontally;"End"->Alignment.End;else->Alignment.Start}){
            if(c.components().isEmpty()) Text("Choose components below")
            for(part in c.components()) when(part){
                "Earnings"->{
                    Text("${if(r.days>1||r.end!=r.now) "${r.start} – ${r.end}" else c["Period"]} · Estimated earnings",style=MaterialTheme.typography.labelLarge,color=ink.copy(.72f))
                    val money=c.money(r.amount)
                    Text(money,fontSize=min(c.getValue("Size").toInt(),if(money.length>11)22 else 48).sp,
                        fontFamily=when(c["Font"]){"Mono"->FontFamily.Monospace;"Serif"->FontFamily.Serif;else->FontFamily.Default},
                        fontWeight=if(c["Weight"]=="Bold")FontWeight.Bold else FontWeight.Normal)
                }
                "Growth"->if(r.change.isNotEmpty())Text(r.change+"  vs previous",color=if(r.amount<r.previous)c.color("Loss") else c.color("Gain"),fontWeight=FontWeight.SemiBold)
                "Chart"->if(!hidden)ChartView(r)
                "Top apps"->if(!hidden) r.ranked.take(c.getValue("Count").toInt()).forEachIndexed { i,group->
                    PairLine(if(c["Names"]=="On")group.first().name else "#${i+1}",c.money(group.total()))
                }
                "Metrics"->if(!hidden)r.metrics.forEach { (k,v)->PairLine(k,v) }
                "Goal"->if(!hidden){
                    PairLine("${c["Cycle"]} goal","%.0f%%".format(100*r.progress))
                    LinearProgressIndicator(progress={r.progress.toFloat().coerceIn(0f,1f)},modifier=Modifier.fillMaxWidth(),color=c.color("Goal color"))
                }
            }
        }
    }
}
@Composable fun Choice(label:String,value:String,items:List<String>,names:Map<String,String> = emptyMap(),change:(String)->Unit){
    var open by remember { mutableStateOf(false) }
    Box {
        PairLine(label,(names[value]?:value)+"  ›",Modifier.clickable { open=true }.heightIn(min=42.dp))
        DropdownMenu(open,{open=false}){
            items.forEach { option->DropdownMenuItem(text={Text(names[option]?:option)},onClick={change(option);open=false}) }
        }
    }
}
