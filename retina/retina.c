// version.dll proxy: gives the game the full Retina resolution without touching other games in the bottle.
//
// Wine reads RetinaMode once, when a process loads the Mac display driver, and only from a bottle-wide key.
// This DLL is loaded before the game touches the display, so it sets the key, makes this process load the driver
// and removes the key again. Switching to the doubled mode with CDS_FULLSCREEN publishes it to the game, and Wine's
// explorer.exe switches back when the game exits or crashes.
#include <windows.h>

static const wchar_t DRIVER_KEY[] = L"Software\\Wine\\Mac Driver", RETINA[] = L"RetinaMode";

// Wine's own cache of the main display, filled before the game starts. Reading it does not load the driver.
static BOOL read_display(const wchar_t *value, void *data, DWORD size, DWORD *read)
{
    static const wchar_t MACHINE[] = L"\\Registry\\Machine\\";
    wchar_t device[MAX_PATH], key[2 * MAX_PATH] = L"System\\CurrentControlSet\\Hardware Profiles\\Current\\";
    DWORD device_size = sizeof(device);
    if (RegGetValueW(HKEY_LOCAL_MACHINE, L"HARDWARE\\DEVICEMAP\\VIDEO", L"\\Device\\Video0", RRF_RT_REG_SZ, NULL, device, &device_size)
        || lstrlenW(device) < ARRAYSIZE(MACHINE)) return FALSE;
    lstrcatW(key, device + ARRAYSIZE(MACHINE) - 1);
    *read = size;
    return !RegGetValueW(HKEY_LOCAL_MACHINE, key, value, RRF_RT_REG_BINARY, NULL, data, read);
}

// The current mode with twice the pixels, if the display has it. A 1x display or projector does not.
static BOOL find_retina_mode(DEVMODEW *retina)
{
    static DEVMODEW modes[1024];
    DEVMODEW current = {0};
    DWORD size;
    if (!read_display(L"Current", &current.dmFields, sizeof(current) - offsetof(DEVMODEW, dmFields), &size)) return FALSE;
    if (!read_display(L"Modes", modes, sizeof(modes), &size)) return FALSE;
    for (DWORD i = 0; i < size / sizeof(*modes); i++)
    {
        *retina = modes[i];
        if (retina->dmPelsWidth == 2 * current.dmPelsWidth && retina->dmPelsHeight == 2 * current.dmPelsHeight
            && retina->dmDisplayFrequency == current.dmDisplayFrequency) return TRUE;
    }
    return FALSE;
}

static void enable_retina_for_this_process(void)
{
    DEVMODEW retina;
    // High Resolution Mode is already on for the whole bottle: nothing to do and nothing to clean up.
    if (!RegGetValueW(HKEY_CURRENT_USER, DRIVER_KEY, RETINA, RRF_RT_ANY, NULL, NULL, NULL)) return;
    if (!find_retina_mode(&retina)) return;

    RegSetKeyValueW(HKEY_CURRENT_USER, DRIVER_KEY, RETINA, REG_SZ, L"y", 2 * sizeof(wchar_t));
    ReleaseDC(NULL, GetDC(NULL));  // loads the driver
    RegDeleteKeyValueW(HKEY_CURRENT_USER, DRIVER_KEY, RETINA);
    ChangeDisplaySettingsExW(NULL, &retina, NULL, CDS_FULLSCREEN, NULL);
}

BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, void *reserved)
{
    if (reason != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(self);
    enable_retina_for_this_process();
    return TRUE;
}

static FARPROC original(const char *name)
{
    static HMODULE version;
    if (!version) version = LoadLibraryW(L"C:\\windows\\system32\\version.dll");
    return GetProcAddress(version, name);
}

// Every export takes at most eight integer or pointer arguments, which the x64 calling convention passes alike.
typedef INT_PTR P;
#define FORWARD(name) \
    __declspec(dllexport) P proxy_##name(P a, P b, P c, P d, P e, P f, P g, P h) \
    { return ((P (*)(P, P, P, P, P, P, P, P))original(#name))(a, b, c, d, e, f, g, h); }

FORWARD(GetFileVersionInfoA)
FORWARD(GetFileVersionInfoW)
FORWARD(GetFileVersionInfoExA)
FORWARD(GetFileVersionInfoExW)
FORWARD(GetFileVersionInfoSizeA)
FORWARD(GetFileVersionInfoSizeW)
FORWARD(GetFileVersionInfoSizeExA)
FORWARD(GetFileVersionInfoSizeExW)
FORWARD(VerFindFileA)
FORWARD(VerFindFileW)
FORWARD(VerInstallFileA)
FORWARD(VerInstallFileW)
FORWARD(VerLanguageNameA)
FORWARD(VerLanguageNameW)
FORWARD(VerQueryValueA)
FORWARD(VerQueryValueW)
