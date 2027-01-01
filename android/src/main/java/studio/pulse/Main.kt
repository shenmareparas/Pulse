package studio.pulse

import android.accounts.AccountManager
import androidx.compose.runtime.saveable.rememberSaveable
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.*
import androidx.activity.result.IntentSenderRequest
import androidx.activity.result.contract.ActivityResultContracts.*
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.List
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.unit.*
import androidx.lifecycle.lifecycleScope
import com.google.android.gms.auth.api.identity.Identity
import kotlinx.coroutines.*
import org.json.*
import java.time.LocalDate
import java.util.Date

class Main:ComponentActivity(){
    var revision by mutableIntStateOf(0)
    var message by mutableStateOf("")
    var pending=""
    fun connect(email:String) {
        prefs.edit().putStringSet("accounts",accounts.toSet()+email).apply()
        message=""
        revision++
    }
    private fun finishConsent(token:String?){
        when {
            pending.isBlank() -> message="Account selection was lost. Choose your account again."
            token.isNullOrBlank() -> message="No access token returned. Check AdMob read access and retry."
            else -> connect(pending)
        }
        pending=""
    }
    private val consent=registerForActivityResult(StartIntentSenderForResult()){ result->
        val data=result.data
        if(data==null){
            message=if(result.resultCode==RESULT_CANCELED)googleFailure(16)
                else "Google returned an empty result. Check Google Play services and retry."
            pending=""
        } else try {
            // Google can include a specific API status even on a cancelled activity.
            val auth=Identity.getAuthorizationClient(this).getAuthorizationResultFromIntent(data)
            finishConsent(auth.accessToken)
        } catch(e:Exception){
            pending=""
            message=authFailure(e)
        }
    }
    private val picker=registerForActivityResult(StartActivityForResult()){ result->
        val email=result.data?.getStringExtra(AccountManager.KEY_ACCOUNT_NAME)?:return@registerForActivityResult
        pending=email
        lifecycleScope.launch {
            try {
                val auth=authorize(email)
                if(auth.hasResolution())consent.launch(IntentSenderRequest.Builder(requireNotNull(auth.pendingIntent)).build())
                else finishConsent(auth.accessToken)
            } catch(e:CancellationException){ throw e }
            catch(e:Exception){
                pending=""
                message=authFailure(e)
            }
        }
    }
    override fun onCreate(savedInstanceState:Bundle?){
        super.onCreate(savedInstanceState)
        pending=savedInstanceState?.getString("email").orEmpty()
        schedule()
        setContent {
            var theme by remember { mutableStateOf(prefs.getString("theme","System")!!) }
            val dark=theme=="Dark"||theme=="System"&&isSystemInDarkTheme()
            val colors=if(android.os.Build.VERSION.SDK_INT>=31) {
                if(dark)dynamicDarkColorScheme(this) else dynamicLightColorScheme(this)
            } else if(dark)darkColorScheme() else lightColorScheme()
            MaterialTheme(colorScheme=colors){Dashboard(theme){theme=it;prefs.edit().putString("theme",it).apply()}}
        }
    }
    override fun onSaveInstanceState(outState:Bundle){outState.putString("email",pending);super.onSaveInstanceState(outState)}
    @Composable fun Dashboard(theme:String,setTheme:(String)->Unit){
        val studio=remember { this@Main.studio }
        var saved by remember { mutableStateOf(saved()) }
        val clicked=remember { saved.getOrNull(intent.getIntExtra("slot",-1)) }
        var config by remember { mutableStateOf((if(clicked!=null)config()-"Members" else config())+clicked.orEmpty().filterKeys { it in listOf("Account","App","Period","Currency","Privacy") }) }
        var page by rememberSaveable { mutableStateOf(clicked?.get("Destination")?:"Overview") }
        var kind by remember { mutableStateOf("network") }
        var dim by remember { mutableStateOf("None") }
        var draft by remember { mutableStateOf<Config?>(null) }
        var slot by remember { mutableIntStateOf(-1) }
        var snapshot by remember { mutableStateOf(Snapshot(emptyList(),0)) }
        var busy by remember { mutableStateOf(false) }
        var output by remember { mutableStateOf("") }
        val export=rememberLauncherForActivityResult(CreateDocument("application/json")) { uri->
            if(uri!=null)runCatching { contentResolver.openOutputStream(uri)!!.bufferedWriter().use { it.write(output) } }.onFailure { message="Export failed" }
        }
        val importFile=rememberLauncherForActivityResult(OpenDocument()){uri->
            if(uri!=null)runCatching {
                val buf=CharArray(32769)
                val n=contentResolver.openInputStream(uri)!!.bufferedReader().use { it.read(buf) }
                require(n in 1..32768)
                val obj=JSONObject(String(buf,0,n))
                require(obj.has("Template"))
                slot=-1
                draft=studio.clean(obj.strings())
            }.onFailure { message="Invalid widget file" }
        }
        val active=draft?:config
        val reportPage=page=="Reports"
        val type=if(reportPage)kind else "network"
        val dimension=if(reportPage)dim else "None"
        val id=key(active,type,dimension)
        LaunchedEffect(id,revision){
            busy=true
            snapshot=Snapshot(emptyList(),0)
            snapshot=withContext(Dispatchers.IO){load(active,type,dimension)}
            snapshot=withContext(Dispatchers.IO){load(active,type,dimension,true)}
            busy=false
            if(type=="network"&&dimension=="None")refreshWidgets()
        }
        fun save(list:List<Config>){
            saved=list
            prefs.edit().putString("widgets",JSONArray(list.map { JSONObject(it) }).toString()).apply()
            schedule()
            lifecycleScope.launch { refreshWidgets() }
        }
        fun set(k:String,v:String){
            config=config+(k to v)
            prefs.edit().putString("config",JSONObject(config).toString()).apply()
        }
        val icons=listOf(Icons.Default.Home,Icons.AutoMirrored.Filled.List,Icons.Default.DateRange,Icons.Default.Build,Icons.Default.Settings)
        Scaffold(containerColor=MaterialTheme.colorScheme.surfaceContainerLow,bottomBar={
            if(draft==null) NavigationBar {
                pages.forEachIndexed { i,p->NavigationBarItem(page==p,{page=p},{Icon(icons[i],p)},label={Text(p,fontSize=10.sp,maxLines=1)}) }
            }
        }) { padding->
            Box(Modifier.padding(padding)){
                val edit=draft
                if(edit!=null){
                    Editor(studio,edit,snapshot,{draft=it},{draft=null}){
                        val item=studio.clean(edit)
                        save(if(slot<0)saved+item else saved.toMutableList().also { it[slot]=item })
                        draft=null
                    }
                    return@Box
                }
                key(page){
                    var from by remember { mutableStateOf("") }
                    var to by remember { mutableStateOf("") }
                    val range=runCatching {
                        val a=LocalDate.parse(from)
                        val b=LocalDate.parse(to)
                        require(a<=b&&b<=today()&&a>=today().minusDays(59))
                        a to b
                    }.getOrNull()
                    val r=Report(snapshot.rows,config,range=range)
                    val apps=snapshot.rows.associate { it.app to it.name }
                    Column(Modifier.verticalScroll(rememberScrollState()).padding(16.dp),verticalArrangement=Arrangement.spacedBy(12.dp)){
                        Row(verticalAlignment=Alignment.CenterVertically){
                            Text(page,Modifier.weight(1f),style=MaterialTheme.typography.headlineLarge)
                            IconButton({revision++}){Icon(Icons.Default.Refresh,"Refresh")}
                        }
                        Text(listOfNotNull(snapshot.error.takeIf { it.isNotBlank() },if(snapshot.time>0)Date(snapshot.time).toString() else null,
                            config["Currency"],"Pacific").joinToString("  ·  "),style=MaterialTheme.typography.labelMedium)
                        if(busy)LinearProgressIndicator(Modifier.fillMaxWidth())
                        if(message.isNotEmpty())Text(message,color=MaterialTheme.colorScheme.error)
                        if(page in pages.take(3))Panel {
                            Choice("Period",config.getValue("Period"),studio.options.getValue("Period")){set("Period",it);from="";to=""}
                            Choice("Publisher",config.getValue("Account"),listOf("All")+snapshot.rows.map { it.publisher }.distinct()){set("Account",it);set("App","All");set("Members","")}
                            val members=prefs.getStringSet("members",emptySet())!!
                            Choice("App",config.getValue("App"),listOf("All","My group")+apps.keys,apps){
                                set("App",it)
                                set("Members",if(it=="My group")members.joinToString("|") else "")
                            }
                        }
                        if(page in pages.take(3)&&accounts.isNotEmpty()&&snapshot.time==0L&&!reportPage){
                            Panel { Text(if(busy)"Loading report…" else "No cached report. Check your connection or reconnect in Settings.") }
                            return@Column
                        }
                        when(page){
                            "Overview"->{
                                Preview(Report(snapshot.rows,config+("Parts" to "Earnings,Growth,Chart,Goal")),true)
                                Heading("Top apps")
                                if(config["Privacy"]!="On") Panel { r.ranked.take(5).forEach { PairLine(it.first().name,config.money(it.total())) } }
                            }
                            "Apps"->{
                                Heading("Tap an app for reports · check to group")
                                if(config["Privacy"]!="On") Panel {
                                    r.ranked.forEach { rows->
                                        val app=rows.first().app
                                        val members=prefs.getStringSet("members",emptySet())!!
                                        Row(verticalAlignment=Alignment.CenterVertically){
                                            Checkbox(app in members,{
                                                val next=if(it)members+app else members-app
                                                prefs.edit().putStringSet("members",next).apply()
                                                if(config["App"]=="My group")set("Members",next.joinToString("|")) else revision++
                                            })
                                            PairLine(rows.first().name,config.money(rows.total()),Modifier.clickable {set("App",app);set("Members","");page="Reports"})
                                        }
                                    }
                                }
                            }
                            "Reports"->{
                                Panel {
                                    Choice("Report",kind,listOf("network","mediation")){kind=it;dim="None"}
                                    Choice("Breakdown",dim,listOf("None","COUNTRY","FORMAT","AD_UNIT")+if(kind=="mediation")listOf("AD_SOURCE") else emptyList()){dim=it}
                                    Row {
                                        OutlinedTextField(from,{from=it},Modifier.weight(1f),label={Text("From YYYY-MM-DD")})
                                        OutlinedTextField(to,{to=it},Modifier.weight(1f),label={Text("To YYYY-MM-DD")})
                                    }
                                    if(range==null&&(from+to).isNotBlank())Text("Enter dates within 60 days. Showing selected period.")
                                }
                                if(accounts.isNotEmpty()&&snapshot.time==0L)Text("No cached report")
                                else Preview(Report(snapshot.rows,config+("Parts" to "Earnings,Chart,Metrics"),range=range),true)
                                if(dim!="None"&&config["Privacy"]!="On")Panel {
                                    r.current.groupBy { it.detail }.forEach { (name,rows)->PairLine(name,config.money(rows.total())) }
                                }
                            }
                            "Widgets"->{
                                Heading("Saved widgets")
                                saved.forEachIndexed { i,c->
                                    Panel {
                                        PairLine(c.getValue("Name"),c.getValue("Period"),Modifier.clickable {slot=i;draft=c})
                                        Row {
                                            TextButton({slot=i;draft=c}){Text("Edit")}
                                            TextButton({save(saved+(c+("Name" to "${c["Name"]} copy")))}){Text("Duplicate")}
                                            TextButton({output=JSONObject(studio.clean(c)).toString(2);export.launch("Pulse.json")}){Text("Export")}
                                        }
                                    }
                                }
                                Text("Add Pulse on your home screen. Tap ↻ on each widget to cycle saved designs.")
                                Heading("Templates")
                                Panel {
                                    studio.templates.keys.forEach { name->
                                        val item=studio.template(name)+mapOf("Currency" to config.getValue("Currency"),"Privacy" to config.getValue("Privacy"))
                                        Column(Modifier.fillMaxWidth().clickable {slot=-1;draft=item}){
                                            PairLine(name,"Create  ›")
                                            if(snapshot.time!=0L||accounts.isEmpty())Preview(Report(snapshot.rows,item))
                                        }
                                        HorizontalDivider()
                                    }
                                }
                                OutlinedButton({importFile.launch(arrayOf("application/json","text/plain"))}){Text("Import widget")}
                            }
                            "Settings"->{
                                Heading("Google accounts")
                                Panel {
                                    accounts.forEach { email->PairLine(email,"Remove",Modifier.clickable {
                                        prefs.edit().putStringSet("accounts",accounts.toSet()-email).apply()
                                        Cache(this@Main).use { it.writableDatabase.delete("cache",null,null) }
                                        revision++
                                    }) }
                                    Button({message="";picker.launch(AccountManager.newChooseAccountIntent(null,null,arrayOf("com.google"),null,null,null,null))}){Text("Connect Google account")}
                                }
                                GoogleSetup(message.isNotBlank())
                                Panel {
                                    Choice("Appearance",theme,listOf("System","Light","Dark"),change=setTheme)
                                    listOf("Currency","Privacy","Target","Cycle","Refresh").forEach { k->
                                        Choice(k,config.getValue(k),studio.options.getValue(k)){set(k,it);schedule()}
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
