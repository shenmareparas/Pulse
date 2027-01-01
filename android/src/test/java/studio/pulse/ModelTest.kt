package studio.pulse

import org.junit.Test
import org.junit.Assert.*
import org.json.JSONObject
import java.io.File

class ModelTest {
    val studio=Studio(File("../shared/assets/studio.json").readText())
    val c=studio.template("Overview")
    val rows=sample(File("../shared/assets/sample.json").readText(),"USD")
    @Test fun combined(){
        val r=Report(rows,c)
        assertEquals(248.63,r.amount,.000001)
        assertEquals(3,r.ranked.size)
        assertEquals(203.53,Report(rows,c+("Account" to "North")).amount,.00001)
        assertEquals(45.1,Report(rows,c+("App" to rows[2].app)).amount,.00001)
        assertEquals("—",Report(emptyList(),c).change)
        assertEquals(7,r.trend.size)
    }
    @Test fun roundtrip(){
        for(name in studio.templates.keys) for(size in studio.options.getValue("Family")){
            val item=studio.template(name)+("Family" to size)
            assertEquals(item,studio.clean(JSONObject(JSONObject(item).toString()).strings()+("token" to "secret")))
        }
    }
    @Test fun formatting(){
        for(currency in studio.options.getValue("Currency")){
            val settings=c+mapOf("Currency" to currency,"Compact" to "On")
            assertTrue(settings.money(1.25e10).endsWith("B"))
            assertEquals("••••",(settings+("Privacy" to "On")).money(1e10))
        }
    }
    @Test fun weighted(){
        val r=Report(listOf(rows.first().copy(clicks=1,impressions=1),rows.last().copy(day=today(),clicks=0,impressions=99)),c)
        assertEquals("1.00%",r.metrics["CTR"])
        assertEquals("Earnings,Goal",studio.clean(c+("Parts" to "Earnings,Goal,Goal,invalid"))["Parts"])
    }
}
