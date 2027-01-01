package studio.pulse
import org.junit.Assert.*
import org.junit.Test

class AuthorizationTest {
    @Test fun separateCauses(){
        assertTrue(googleFailure(10).contains("SHA-1"))
        assertTrue(googleFailure(7).contains("internet"))
        assertTrue(googleFailure(16).contains("Consent"))
        assertTrue(googleFailure(999).contains("999"))
    }
    @Test fun noRawErrors(){
        assertFalse(authFailure(IllegalArgumentException("secret")).contains("secret"))
    }
}
