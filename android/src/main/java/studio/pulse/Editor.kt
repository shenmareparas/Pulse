package studio.pulse

import androidx.compose.runtime.*
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.ui.*
import androidx.compose.ui.unit.*
import androidx.activity.compose.BackHandler

@Composable fun Editor(studio:Studio,c:Config,snapshot:Snapshot,update:(Config)->Unit,cancel:()->Unit,done:()->Unit){
    BackHandler(onBack=cancel)
    fun set(key:String,value:String)=update(c+(key to value))
    val ordered=c.components()
    val apps=snapshot.rows.associate { it.app to it.name }
    Column(Modifier.fillMaxSize().padding(horizontal=16.dp),horizontalAlignment=Alignment.CenterHorizontally){
        Row(verticalAlignment=Alignment.CenterVertically) {
            TextButton(cancel){Text("Cancel")}
            Text("Edit Widget",Modifier.weight(1f),style=MaterialTheme.typography.titleLarge)
            Button(done){Text("Done")}
        }
        BoxWithConstraints(Modifier.weight(1f)) {
            val limit=maxHeight*.45f
            Column(horizontalAlignment=Alignment.CenterHorizontally){
                Box(Modifier.heightIn(max=limit).verticalScroll(rememberScrollState())){
                    if(snapshot.time==0L&&snapshot.error!="Sample data")Text("Waiting for report")
                    else Preview(Report(snapshot.rows,c))
                }
                Row {
                    listOf("Small","Medium","Large").forEach { size->
                        FilterChip(c["Family"]==size,{set("Family",size)},{Text(size)},Modifier.padding(3.dp))
                    }
                }
                Column(Modifier.weight(1f).verticalScroll(rememberScrollState()),verticalArrangement=Arrangement.spacedBy(10.dp)){
                    Text(snapshot.error.ifBlank { "Android · Resize on home screen" })
                    OutlinedTextField(c.getValue("Name"),{set("Name",it)},label={Text("Name")},singleLine=true)
                    Heading("Components")
                    Panel {
                        (ordered+(parts-ordered.toSet())).forEachIndexed { i,part->
                            Row(verticalAlignment=Alignment.CenterVertically){
                                Text(part,Modifier.weight(1f))
                                if(part in ordered){
                                    fun move(to:Int) {
                                        val list=ordered.toMutableList()
                                        list.add(to,list.removeAt(i))
                                        set("Parts",list.joinToString(","))
                                    }
                                    TextButton({move(i-1)},enabled=i>0){Text("↑")}
                                    TextButton({move(i+1)},enabled=i<ordered.lastIndex){Text("↓")}
                                }
                                Switch(part in ordered,{set("Parts",(if(it) ordered+part else ordered-part).joinToString(","))})
                            }
                        }
                    }
                    studio.groups.forEach { (title,fields)->
                        Heading(title)
                        Panel {
                            fields.forEach { (k,choices)->
                                val v=c.getValue(k)
                                when {
                                    k=="Account"->Choice(k,v,listOf("All")+snapshot.rows.map { it.publisher }.distinct()){update(c+mapOf(k to it,"App" to "All"))}
                                    k=="App"->Choice(k,v,listOf("All")+apps.keys,apps){set(k,it)}
                                    k=="Accent"||k=="Surface"->{
                                        Text(k)
                                        Row { choices.forEach { hex->
                                            TextButton({set(k,hex)},colors=ButtonDefaults.textButtonColors(contentColor=androidx.compose.ui.graphics.Color(android.graphics.Color.parseColor(hex)))){
                                                Text(if(v==hex)"◉" else "●",fontSize=25.sp)
                                            }
                                        }}
                                    }
                                    k=="Size"||k=="Spacing"->{
                                        val steps=choices.map { it.toInt() }.sorted()
                                        Text("$k   $v")
                                        Slider(steps.indexOf(v.toInt()).toFloat(),{set(k,steps[kotlin.math.round(it).toInt()].toString())},valueRange=0f..steps.lastIndex.toFloat(),steps=steps.size-2)
                                    }
                                    choices.toSet()==setOf("On","Off")->Row(verticalAlignment=Alignment.CenterVertically){
                                        Text(k,Modifier.weight(1f))
                                        Switch(v=="On",{set(k,if(it)"On" else "Off")})
                                    }
                                    else->Choice(k,v,choices){set(k,it)}
                                }
                            }
                        }
                    }
                    TextButton({update(studio.template(c.getValue("Template")))}){Text("Reset to template")}
                    Spacer(Modifier.height(24.dp))
                }
            }
        }
    }
}
