using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.Networking; // จำเป็นต้องใช้สำหรับการยิง API
using System.Collections;
using System;
using System.Text.RegularExpressions;

public class LicenseManager : MonoBehaviour
{
    //[Header("Test Mode")]
    //[Tooltip("เปิดโหมดทดสอบเพื่อข้ามการตรวจสอบ License (สำหรับการพัฒนาและทดสอบ)")]
    //public bool isLocalTest = false; // เปิดโหมดทดสอบเพื่อข้ามการตรวจสอบ License
    //[Tooltip("กำหนดรหัส License ที่ใช้ในโหมดทดสอบ (ถ้า isLocalTest เป็น true)")]
    //public string testLicenseKey = "TEST-KEY-1234-5678"; // รหัส License ที่ใช้ในโหมดทดสอบ
    
    [Header("UI Elements")]
    public TMP_InputField licenseInputField;

    [Header("Popups")]
    public GameObject popupSuccess;
    public GameObject popupFail;
    public TMP_Text popupFailText; // ลาก Text ใน Popup Fail มาใส่เพื่อแสดงสาเหตุที่ผิดพลาด

    [Header("Settings")]
    public string mainMenuSceneName = "MainMenuScene"; // ชื่อ Scene เมนูหลักของคุณ
    private string apiBaseUrl = "https://ld-api.uat.rtt.in.th"; // อ้างอิงจากโค้ดเดิม

    private const string SaveLicenseKeyPref = "HADTHAILICENSE"; // คีย์สำหรับเก็บ License ใน PlayerPrefs

    void Start()
    {
        if (popupSuccess != null) popupSuccess.SetActive(false);
        if (popupFail != null) popupFail.SetActive(false);

        if (PlayerPrefs.HasKey(SaveLicenseKeyPref))
        {
            string savedKey = PlayerPrefs.GetString(SaveLicenseKeyPref);
            if (!string.IsNullOrEmpty(savedKey))
            {
                Debug.Log($"พบข้อมูล License ที่เคยบันทึกไว้: {savedKey}");
                SceneManager.LoadScene(mainMenuSceneName); // ถ้ามี License ที่เคยบันทึกไว้แล้ว ให้ข้ามไปเมนูหลัก
                return;
            }
        }
    }

    // ฟังก์ชันจัดรูปแบบรหัส (ถอดแบบมาจาก NormalizeLicenseKey ในตัวอย่าง)
    string NormalizeLicenseKey(string keyNum)
    {
        if (string.IsNullOrWhiteSpace(keyNum)) return string.Empty;
        return Regex.Replace(keyNum.ToUpperInvariant(), "[^A-Z0-9]", "");
    }

    // ฟังก์ชันดึงข้อความข้อผิดพลาดจาก JSON ของ Server (ถอดแบบมาจาก GetLicenseApiMessage)
    string GetLicenseApiMessage(string jsonContent)
    {
        if (string.IsNullOrWhiteSpace(jsonContent)) return string.Empty;
        Match match = Regex.Match(jsonContent, "\"msg\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
        if (match.Success) return match.Groups[1].Value.Trim().ToUpperInvariant();
        return jsonContent.Trim().ToUpperInvariant();
    }

    // ฟังก์ชันดึง Hardware ID (UID) บน Windows เพื่อยืนยันเครื่อง (ใช้ SystemInfo ของ Unity แทน WMI)
    string GetDeviceUID()
    {
        string platformUid = GetPlatformStableDeviceId();
        if (!string.IsNullOrWhiteSpace(platformUid))
        {
            return platformUid;
        }

        return SystemInfo.deviceUniqueIdentifier;
    }

    string GetPlatformStableDeviceId()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject contentResolver = currentActivity.Call<AndroidJavaObject>("getContentResolver"))
            using (AndroidJavaClass secure = new AndroidJavaClass("android.provider.Settings$Secure"))
            {
                string androidId = secure.CallStatic<string>("getString", contentResolver, "android_id");
                if (!string.IsNullOrWhiteSpace(androidId))
                {
                    return "ANDROID-" + androidId.Trim().ToUpperInvariant();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Unable to read Android ID. Falling back to SystemInfo.deviceUniqueIdentifier. " + ex.Message);
        }
#elif UNITY_IOS && !UNITY_EDITOR
        string vendorId = UnityEngine.iOS.Device.vendorIdentifier;
        if (!string.IsNullOrWhiteSpace(vendorId))
        {
            return "IOS-" + vendorId.Trim().ToUpperInvariant();
        }
#endif

        return string.Empty;
    }

    // เมื่อกดปุ่ม "ยืนยัน License" จะมาเรียกฟังก์ชันนี้
    public void OnClickValidateLicense()
    {
        string rawKey = licenseInputField.text;
        string normalizedKey = NormalizeLicenseKey(rawKey);

        if (string.IsNullOrEmpty(normalizedKey))
        {
            ShowFailPopup("กรุณากรอก License Key");
            return;
        }

        //if(isLocalTest)
        //{
        //    RunLocalTest(normalizedKey);
        //}
        else
        {
        // เริ่มต้นยิง API แบบไม่ทำให้เกมค้างด้วย Coroutine
            StartCoroutine(ActivateLicenseRoutine(normalizedKey)); 
        }
    }

    //void RunLocalTest(string keyNum)
    //{
        // string normalizedTestKey = NormalizeLicenseKey(testLicenseKey);
        // if (keyNum == normalizedTestKey)
        // {
            // Debug.Log("Test Mode: License Validated Successfully");
            // popupSuccess.SetActive(true);
            // if (popupFail != null) popupFail.SetActive(false);
        // }
        // else if (keyNum == "Test Fail")
        // {
        //     ShowFailPopup("[Local Test] License code ถูกผูกกับเครื่องอื่นอยู่");
        // }
        // else
        // {
            // ShowFailPopup("");
        // }
    //}

    // Coroutine สำหรับติดต่อ Server
    IEnumerator ActivateLicenseRoutine(string keyNum)
    {
        string uid = GetDeviceUID();
        string url = $"{apiBaseUrl}/api/license/activate-product?prgVersion=1";

        Debug.LogWarning($"[SENDING TO SERVER] -> URL: {url} | License Key: {keyNum} | Device UID: {uid}");

        // สร้าง Form ข้อมูลเพื่อส่งแบบ POST (เหมือนการ AddParameter ใน RestSharp)
        WWWForm form = new WWWForm();
        form.AddField("keyNum", keyNum);
        form.AddField("uid", uid);

        using (UnityWebRequest webRequest = UnityWebRequest.Post(url, form))
        {
            // ส่งคำขอไปยัง Server และรอผลลัพธ์
            yield return webRequest.SendWebRequest();

            // ตรวจสอบความผิดพลาดด้าน Network
            if (webRequest.result == UnityWebRequest.Result.ConnectionError || 
                webRequest.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError("Network Error: " + webRequest.error);
                ShowFailPopup("ไม่สามารถเชื่อมต่ออินเทอร์เน็ตได้ กรุณาลองใหม่");
            }
            else
            {
                // สำเร็จ: อ่านค่าข้อความที่ตอบกลับจาก Server
                string rawResponse = webRequest.downloadHandler.text;
                string apiMessage = GetLicenseApiMessage(rawResponse);

                Debug.Log($"API Response: {rawResponse} -> Message parsed: {apiMessage}");

                if (apiMessage == "OK")
                {
                    // สถานการณ์ที่ 1: ผ่าน
                    popupSuccess.SetActive(true);
                    if (popupFail != null) popupFail.SetActive(false);
                }
                else if (apiMessage == "CHANGE_SERIAL")
                {
                    // สถานการณ์ที่ 2: ไม่ผ่าน (เฉพาะกรณีสลับเครื่อง)
                    ShowFailPopup("License ถูกผูกกับเครื่องอื่นอยู่ กรุณาติดต่อผู้ดูแลระบบ");
                }
                else
                {
                    // สถานการณ์ที่ 2: ไม่ผ่าน (รหัสผิด หรือสาเหตุอื่นๆ)
                    ShowFailPopup("");
                }
            }
        }
    }

    void ShowFailPopup(string message)
    {
        if (popupFail != null)
        {
            popupFail.SetActive(true);
            if (popupFailText != null)
            {
               popupFailText.text = message; // เปลี่ยนคำเตือนบน UI ตามจริง 
            } 
        }
        if (popupSuccess != null) popupSuccess.SetActive(false);
    }

    // ปุ่มตกลงใน Popup Success เพื่อเปลี่ยนหน้าไปเมนูหลัก
    public void GoToMainMenu()
    {
        string currntKey = licenseInputField.text;
        if (!string.IsNullOrEmpty(currntKey))
        {
            string normalizedKey = NormalizeLicenseKey(currntKey);
            PlayerPrefs.SetString(SaveLicenseKeyPref, normalizedKey); // บันทึก License ที่ผ่านการตรวจสอบแล้วลง PlayerPrefs
        }
        // else if (isLocalTest) // ในกรณีที่เป็นโหมดทดสอบและไม่มีการกรอก License จริง ให้บันทึก License ทดสอบแทน
        // {
            // PlayerPrefs.SetString(SaveLicenseKeyPref, NormalizeLicenseKey(testLicenseKey));
        // }
        PlayerPrefs.Save();

        Debug.Log("บันทึก License ลงมือถือเรียบร้อย กำลังเปลี่ยนหน้า...");
        SceneManager.LoadScene(mainMenuSceneName);
    }

    // ปุ่มลองใหม่ใน Popup Fail เพื่อปิดหน้าต่างแจ้งเตือน
    public void ClosePopupFail()
    {
        if (popupFail != null) popupFail.SetActive(false);
    }
}
