# 🔧 Troubleshooting Guide - Enjeksiyon Hataları

## ❌ "Enjeksiyon tamamlanamadı" Hatası

Bu hata, **tüm injection metodlarının başarısız olduğu** anlamına gelir. Artık detaylı hata mesajları göreceksiniz.

---

## 🔍 Olası Sebepler

### 1. **DLL Dosyası Bulunamıyor**

**Belirti**: Hemen hata veriyor, hiçbir metod denenmedi

**Çözüm**:
```
1. DLL dosyasının varlığını kontrol et
2. Dosya yolu doğru mu?
3. GlobalVariables.DLL_PATH değişkenini kontrol et
```

**Kod ile kontrol**:
```csharp
string fullPath = Application.StartupPath + GlobalVariables.DLL_PATH;
if (!File.Exists(fullPath))
{
    MessageBox.Show($"DLL bulunamadı: {fullPath}");
}
```

---

### 2. **Hedef Process Yönetici İzni Gerektiriyor**

**Belirti**: "OpenProcess başarısız" veya "Access Denied"

**Çözüm**:
```
1. Injector'ı Administrator olarak çalıştır
2. Sağ tık → "Run as administrator"
```

**Test**:
```csharp
// Bu kodu ekleyerek admin kontrolü yapabilirsin
bool isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent())
    .IsInRole(WindowsBuiltInRole.Administrator);
    
if (!isAdmin)
{
    MessageBox.Show("Admin yetkileri gerekli!");
}
```

---

### 3. **Anti-Cheat/Anti-Virus Engelleme**

**Belirti**: İlk birkaç metod çalışıyor ama hepsi başarısız oluyor

**Çözüm**:
```
1. Antivirüs programını geçici olarak kapat
2. Windows Defender'ı devre dışı bırak
3. Anti-cheat varsa, test modunda dene
```

**Kontrol**:
- Task Manager → Performance → CPU → Virtualization: Enabled mi?
- Antivirüs gerçek zamanlı korumayı kapatmış mı?

---

### 4. **Process Protected Process Light (PPL)**

**Belirti**: NT API metodları bile başarısız oluyor

**Çözüm**:
```
PPL korumalı processlere normal yöntemlerle enjeksiyon yapılamaz.
Çözümler:
1. Kernel driver kullan (çok ileri seviye)
2. Process korumasız versiyonunu kullan
3. Test modunda çalıştır
```

**Kontrol**:
```csharp
// Process PPL korumalı mı kontrol et
var ntQueryInfo = GetDelegateForFunction<NtQueryInformationProcessDelegate>(
    ntdllModule, "NtQueryInformationProcess");
// Protection seviyesini kontrol et (ProcessProtectionInformation = 61)
```

---

### 5. **DLL x86/x64 Uyumsuzluğu**

**Belirti**: LoadLibrary çağrısı başarısız oluyor

**Çözüm**:
```
Hedef process 64-bit ise, DLL de 64-bit olmalı!
Hedef process 32-bit ise, DLL de 32-bit olmalı!
```

**Kontrol**:
```csharp
Process targetProcess = Process.GetProcessesByName("mobilemmo-Win64-Shipping")[0];
bool is64Bit = Environment.Is64BitProcess;

MessageBox.Show($"Target: {(IntPtr.Size == 8 ? "64-bit" : "32-bit")}\n" +
                $"Injector: {(is64Bit ? "64-bit" : "32-bit")}");
```

---

### 6. **Syscall Numaraları Yanlış (Ultimate Injector)**

**Belirti**: Ultimate injector kullanılırken hata

**Çözüm**:
```
Windows sürümüne göre syscall numaraları değişir:

Windows 10 20H2: NtOpenProcess = 0x26
Windows 11 21H2: NtOpenProcess = 0x26
Windows 11 22H2: NtOpenProcess = 0x26 (genelde aynı)

Ancak bazı güncellemelerde değişebilir!
```

**Kontrol**:
- Windows sürümünü kontrol et: `winver`
- Syscall numaralarını güncelle

---

## 🛠️ Debug Adımları

### Adım 1: DLL Yolunu Kontrol Et

```csharp
// InjectionHelper.cs içinde ekle:
string dllPath = Application.StartupPath + GlobalVariables.DLL_PATH;
MessageBox.Show($"DLL Yolu: {dllPath}\nVar mı: {File.Exists(dllPath)}");
```

### Adım 2: Process Bulunuyor mu?

```csharp
var processes = Process.GetProcessesByName("mobilemmo-Win64-Shipping");
MessageBox.Show($"Bulunan process sayısı: {processes.Length}");
```

### Adım 3: Admin Yetkileri Var mı?

```csharp
using System.Security.Principal;

bool isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent())
    .IsInRole(WindowsBuiltInRole.Administrator);
    
MessageBox.Show($"Admin yetkileri: {(isAdmin ? "Var ✅" : "Yok ❌")}");
```

### Adım 4: Detaylı Hata Mesajlarını Oku

Yeni versiyonda artık şu mesajları göreceksin:
```
✅ Manuel mapping başarılı
✅ NT API injection başarılı  
✅ Standard injection başarılı

VEYA

❌ Tüm metodlar başarısız:
   - Manuel mapping başarısız oldu
   - NT API hatası: Access Denied
   - Standard injection hatası: ...
```

---

## 💡 Hızlı Çözümler

### Çözüm 1: En Basit Test
```
1. Notepad.exe aç
2. Injector'da process adını "notepad" yap
3. Basit bir test DLL kullan
4. Admin olarak çalıştır
```

### Çözüm 2: Sadece Standard Injection Kullan
```csharp
// Injector.cs içinde:
// Manuel mapping ve NT API metodlarını comment out yap
// Sadece StandardInject() kullan
// Daha basit ve daha az hata verir
```

### Çözüm 3: Ultimate Injector'ı Devre Dışı Bırak
```csharp
// Ultimate çok gelişmiş ve hassas
// İlk önce normal metodları dene
// Ultimate yorumda kalsın
```

---

## 📊 Hata Mesajı Örnekleri ve Anlamları

### "OpenProcess başarısız"
```
Sebep: Process'e erişim izni yok
Çözüm: Admin olarak çalıştır
```

### "VirtualAllocEx başarısız"
```
Sebep: Memory allocation izni yok veya process protected
Çözüm: Admin yetkileri + PPL kontrolü
```

### "WriteProcessMemory başarısız"
```
Sebep: Memory yazma izni yok
Çözüm: DEP (Data Execution Prevention) kontrol et
```

### "CreateRemoteThread başarısız"
```
Sebep: Thread oluşturma izni yok veya anti-cheat engelledi
Çözüm: NT API veya Thread Hijacking kullan
```

### "LoadLibraryA çağrısı başarısız"
```
Sebep: DLL yüklenemedi (eksik dependency, x86/x64 uyumsuzluk)
Çözüm: DLL bağımlılıklarını kontrol et (Dependency Walker)
```

---

## 🔬 İleri Seviye Debug

### Process Monitor ile İzleme

1. **Process Monitor'u indir** (Sysinternals)
2. Filter ekle:
   - Process Name: mobilemmo-Win64-Shipping.exe
   - Operation: Contains "Process"
3. Injector'ı çalıştır
4. Ne olduğunu gör

### WinDbg ile Debug

```
1. WinDbg'yi aç
2. File → Attach to Process
3. mobilemmo-Win64-Shipping seç
4. bp LoadLibraryA (breakpoint koy)
5. Injector'ı çalıştır
6. LoadLibrary çağrısını yakala
```

### API Monitor ile İzleme

```
1. API Monitor'u indir
2. mobilemmo-Win64-Shipping'i izle
3. Kernel32 ve ntdll fonksiyonlarını filtrele
4. Injector'ı çalıştır
5. Hangi API çağrılarının başarısız olduğunu gör
```

---

## 🎯 En Sık Karşılaşılan Sorunlar

### 1. DLL Bulunamadı
```
Çözüm: GlobalVariables.DLL_PATH'i kontrol et
Örnek: "\\CheatDLL.dll" (başında \\ olmalı)
```

### 2. Access Denied
```
Çözüm: Run as Administrator
```

### 3. Anti-Virus Engelleme
```
Çözüm: AV'yi geçici kapat veya exception ekle
```

### 4. x86/x64 Uyumsuzluk
```
Çözüm: Her iki platform için de DLL build et
```

### 5. Protected Process
```
Çözüm: Kernel driver gerekli (çok ileri seviye)
```

---

## 📝 Test Checklist

Şunu dene:

```
☐ DLL dosyası var mı?
☐ DLL yolu doğru mu?
☐ Admin olarak çalıştırıldı mı?
☐ Hedef process çalışıyor mu?
☐ Antivirüs kapatıldı mı?
☐ x86/x64 uyumlu mu?
☐ DLL bağımlılıkları var mı?
☐ Process protected değil mi?
☐ Detaylı hata mesajları okundu mu?
```

---

## 🚨 Acil Durum Çözümü

Hiçbir şey işe yaramazsa:

### Basit Test DLL'i Oluştur

```cpp
// test.cpp
#include <Windows.h>

BOOL APIENTRY DllMain(HMODULE hModule, DWORD ul_reason_for_call, LPVOID lpReserved)
{
    if (ul_reason_for_call == DLL_PROCESS_ATTACH)
    {
        MessageBoxA(NULL, "DLL Loaded!", "Success", MB_OK);
    }
    return TRUE;
}
```

Build et ve bunu inject etmeyi dene. Eğer bu bile çalışmazsa, sorun injector'da değil sistem/izinlerde.

---

## 💬 Yardım İsteme

Eğer hala çözemezsen, şu bilgileri paylaş:

```
1. Windows sürümü (winver)
2. Hedef process adı
3. Admin olarak mı çalıştırıldı?
4. Detaylı hata mesajı (yeni versiyon gösterecek)
5. Antivirüs var mı?
6. x86 mi x64 mü?
```

---

## ✅ Başarı Kontrolü

Enjeksiyon başarılı olduğunda:

```
✅ MessageBox "Başarılı" gösterecek
✅ DLL, target process'e yüklenmiş olacak
✅ DLL'in DllMain fonksiyonu çalışacak
✅ Hedef process crash olmayacak
```

---

**Yeni versiyonda detaylı hata mesajları var, sorunun ne olduğunu gösterecek!**

Şimdi tekrar dene ve bana hangi hata mesajını aldığını söyle! 🔧
