// DecklineTap: pecinha que o Deckline coloca dentro da barra de tarefas do Windows 11 pela ferramenta oficial
// de inspecao de XAML (InitializeXamlDiagnosticsEx). Ela so acompanha os elementos da bandeja e deixa
// invisiveis os que o Deckline pedir. Nada do Windows e alterado em disco: fechar o Deckline mostra tudo de novo.
//
// Pedidos (WM_COPYDATA para a janela "DecklineTap"), texto UTF-16:
//   esconder:<nome1>|<nome2>|...   esconde os elementos com esse Name ou Type (e mostra os que sairam da lista)
//   despejar:<arquivo>             grava a arvore conhecida (para descobrir os nomes)
//   dono:<pid>                     o Deckline que manda agora; quando ele fechar, tudo volta a aparecer
//   margem:<n>                     empurra a bandeja n unidades para a esquerda (abre espaco para o Deckline); 0 desfaz.
//                                  O botao "mostrar a area de trabalho" fica no canto. Responde 1 + largura desse botao.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <ocidl.h>
#include <xamlom.h>
#include <windows.ui.xaml.h>
#include <string>
#include <vector>
#include <map>
#include <set>
#include <cstdio>
#include <algorithm>

using namespace ABI::Windows::UI::Xaml;

// {6F1C2B7A-5E43-4F7D-9A1B-3C8E2D4F0A61}
static const CLSID CLSID_Tap = { 0x6f1c2b7a, 0x5e43, 0x4f7d, { 0x9a, 0x1b, 0x3c, 0x8e, 0x2d, 0x4f, 0x0a, 0x61 } };

// Nome da janela de pedidos. Muda a cada versao da pecinha: uma antiga ainda carregada no Explorer nao responde no lugar
#define TAP_CLASS L"DecklineTap.7"

static HMODULE g_module;
static void Log(const wchar_t* what, HRESULT hr)
{
    wchar_t p[MAX_PATH]; GetTempPathW(MAX_PATH, p); wcscat_s(p, L"DecklineTap.log");
    FILE* f = nullptr; if (_wfopen_s(&f, p, L"a") == 0 && f) { SYSTEMTIME t; GetLocalTime(&t); fwprintf(f, L"%02d:%02d:%02d %s 0x%08X\n", t.wHour, t.wMinute, t.wSecond, what, (unsigned)hr); fclose(f); }
}
static long g_objects;

struct Node { InstanceHandle parent = 0; unsigned index = 0; std::wstring type, name; };

class Tap : public IObjectWithSite, public IVisualTreeServiceCallback2
{
    long refs = 1;
    IXamlDiagnostics* diag = nullptr;
    IVisualTreeService3* tree = nullptr;
    HWND wnd = nullptr;
    std::map<InstanceHandle, Node> nodes;
    // Regras pedidas, uma por elemento:  X = Type ou Name igual a X;  A<B = o A mais proximo acima de cada B;
    // A>B = todo B dentro de um A;  A>B@n = o n-esimo B (na ordem da tela) dentro de um A
    std::vector<std::wstring> wanted;
    bool queued = false;
    double margin = 0;                               // espaco pedido a direita da bandeja
    std::map<InstanceHandle, Thickness> pushed;      // elementos com margem nossa, e a margem original deles
    double cornerWidth = 0;                          // largura do botao "mostrar a area de trabalho"
    std::set<InstanceHandle> hidden;                 // o que esta escondido agora
    HANDLE owner = nullptr, ownerWait = nullptr;

public:
    static Tap* current;

    // ---------- IUnknown ----------
    STDMETHODIMP QueryInterface(REFIID id, void** out) override
    {
        if (!out) return E_POINTER;
        if (id == __uuidof(IUnknown) || id == __uuidof(IObjectWithSite)) *out = static_cast<IObjectWithSite*>(this);
        else if (id == __uuidof(IVisualTreeServiceCallback) || id == __uuidof(IVisualTreeServiceCallback2)) *out = static_cast<IVisualTreeServiceCallback2*>(this);
        else { *out = nullptr; return E_NOINTERFACE; }
        AddRef(); return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&refs); }
    STDMETHODIMP_(ULONG) Release() override { long r = InterlockedDecrement(&refs); if (r == 0) delete this; return r; }

    Tap() { InterlockedIncrement(&g_objects); }
    ~Tap() { InterlockedDecrement(&g_objects); }

    // ---------- IObjectWithSite ----------
    STDMETHODIMP SetSite(IUnknown* site) override
    {
        if (tree) { tree->Release(); tree = nullptr; }
        if (diag) { diag->Release(); diag = nullptr; }
        if (!site) return S_OK;
        HRESULT hr = site->QueryInterface(__uuidof(IXamlDiagnostics), (void**)&diag);
        Log(L"SetSite IXamlDiagnostics", hr);
        if (FAILED(hr)) return hr;
        BSTR init = nullptr;
        if (SUCCEEDED(diag->GetInitializationData(&init)) && init) { Watch(_wtoi(init)); SysFreeString(init); }
        hr = diag->QueryInterface(__uuidof(IVisualTreeService3), (void**)&tree);
        Log(L"SetSite IVisualTreeService3", hr);
        if (FAILED(hr)) return hr;
        current = this; AddRef();
        // Pedir os avisos de dentro do SetSite trava a barra: pede numa thread a parte, como as outras ferramentas fazem
        HANDLE t = CreateThread(nullptr, 0, [](void* p) -> DWORD {
            Tap* self = (Tap*)p; HRESULT r = self->tree->AdviseVisualTreeChange(self); Log(L"AdviseVisualTreeChange", r); self->Release(); return 0;
        }, this, 0, nullptr);
        if (t) CloseHandle(t); else Release();
        return S_OK;
    }
    STDMETHODIMP GetSite(REFIID id, void** out) override { if (!diag) { *out = nullptr; return E_FAIL; } return diag->QueryInterface(id, out); }

    // ---------- Avisos da arvore (na thread da barra de tarefas) ----------
    STDMETHODIMP OnVisualTreeChange(ParentChildRelation rel, VisualElement el, VisualMutationType mut) override
    {
        if (!wnd) { MakeWindow(); Log(L"primeiro aviso, janela", wnd ? S_OK : HRESULT_FROM_WIN32(GetLastError())); }
        if (mut == Add)
        {
            Node& n = nodes[el.Handle];
            n.parent = rel.Parent; n.index = rel.ChildIndex;
            n.type = el.Type ? el.Type : L"";
            n.name = el.Name ? el.Name : L"";
        }
        else { nodes.erase(el.Handle); hidden.erase(el.Handle); pushed.erase(el.Handle); }
        // A arvore muda aos montes: aplica uma vez so, depois que os avisos acabarem
        if ((!wanted.empty() || margin > 0) && !queued && wnd) { queued = true; PostMessageW(wnd, WM_APP + 2, 0, 0); }
        return S_OK;
    }
    STDMETHODIMP OnElementStateChanged(InstanceHandle, VisualElementState, LPCWSTR) override { return S_OK; }

    static bool Is(const Node& n, const std::wstring& x) { return n.name == x || n.type == x; }

    // Ordem na tela: os indices de cada nivel, da raiz ate o elemento
    std::vector<unsigned> Order(InstanceHandle h)
    {
        std::vector<unsigned> o; int guard = 0;
        for (auto it = nodes.find(h); it != nodes.end() && guard++ < 80; it = nodes.find(it->second.parent)) o.insert(o.begin(), it->second.index);
        return o;
    }
    InstanceHandle Above(InstanceHandle h, const std::wstring& x)
    {
        int guard = 0;
        for (auto it = nodes.find(nodes.count(h) ? nodes[h].parent : 0); it != nodes.end() && guard++ < 80; it = nodes.find(it->second.parent))
            if (Is(it->second, x)) return it->first;
        return 0;
    }

    std::set<InstanceHandle> Targets()
    {
        std::set<InstanceHandle> out;
        for (const std::wstring& rule : wanted)
        {
            size_t lt = rule.find(L'<'), gt = rule.find(L'>'), at = rule.find(L'@');
            if (lt != std::wstring::npos)
            {
                std::wstring a = rule.substr(0, lt), b = rule.substr(lt + 1);
                for (auto& kv : nodes) if (Is(kv.second, b)) { InstanceHandle up = Above(kv.first, a); if (up) out.insert(up); }
            }
            else if (gt != std::wstring::npos && at != std::wstring::npos && at > gt)
            {
                std::wstring a = rule.substr(0, gt), b = rule.substr(gt + 1, at - gt - 1); size_t n = (size_t)_wtoi(rule.c_str() + at + 1);
                std::vector<std::pair<std::vector<unsigned>, InstanceHandle>> found;
                for (auto& kv : nodes) if (Is(kv.second, b) && Above(kv.first, a)) found.push_back({ Order(kv.first), kv.first });
                std::sort(found.begin(), found.end());
                if (n < found.size()) out.insert(found[n].second);
            }
            else if (gt != std::wstring::npos)
            {
                std::wstring a = rule.substr(0, gt), b = rule.substr(gt + 1);
                for (auto& kv : nodes) if (Is(kv.second, b) && Above(kv.first, a)) out.insert(kv.first);
            }
            else for (auto& kv : nodes) if (Is(kv.second, rule)) out.insert(kv.first);
        }
        return out;
    }

    void Show(InstanceHandle h, bool visible)
    {
        if (!diag) return;
        IInspectable* obj = nullptr;
        if (FAILED(diag->GetIInspectableFromHandle(h, &obj)) || !obj) return;
        IUIElement* ui = nullptr;
        if (SUCCEEDED(obj->QueryInterface(__uuidof(IUIElement), (void**)&ui)) && ui)
        {
            ui->put_Visibility(visible ? Visibility_Visible : Visibility_Collapsed);
            ui->Release();
            if (visible) hidden.erase(h); else hidden.insert(h);
        }
        obj->Release();
    }

    void Apply()
    {
        queued = false;
        std::set<InstanceHandle> want = Targets();
        std::vector<InstanceHandle> back(hidden.begin(), hidden.end());
        for (InstanceHandle h : back) if (!want.count(h)) Show(h, true);
        for (InstanceHandle h : want) if (!hidden.count(h)) Show(h, false);
        Push();
    }

    // Abre espaco: margem na frente do botao "mostrar a area de trabalho" (ele fica no canto e o resto anda
    // para a esquerda). Se esse botao estiver desligado no Windows, a margem vai na bandeja inteira.
    static bool Equal(const Thickness& a, const Thickness& b) { return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom; }
    IFrameworkElement* Element(InstanceHandle h)
    {
        IInspectable* obj = nullptr; IFrameworkElement* fe = nullptr;
        if (SUCCEEDED(diag->GetIInspectableFromHandle(h, &obj)) && obj) { obj->QueryInterface(__uuidof(IFrameworkElement), (void**)&fe); obj->Release(); }
        return fe;
    }
    void Push()
    {
        if (!diag) return;
        InstanceHandle corner = 0, frame = 0;
        for (auto& kv : nodes)
        {
            if (kv.second.name == L"ShowDesktopStack") corner = kv.first;
            else if (kv.second.type == L"SystemTray.SystemTrayFrame") frame = kv.first;
        }
        cornerWidth = 0;
        if (corner)
        {
            IFrameworkElement* fe = Element(corner);
            if (fe)
            {
                double w = 0; fe->get_ActualWidth(&w);
                IUIElement* ui = nullptr; Visibility v = Visibility_Visible;
                if (SUCCEEDED(fe->QueryInterface(__uuidof(IUIElement), (void**)&ui)) && ui) { ui->get_Visibility(&v); ui->Release(); }
                if (v == Visibility_Visible && w > 0) cornerWidth = w; else corner = 0;
                fe->Release();
            }
            else corner = 0;
        }
        InstanceHandle target = margin > 0 ? (corner ? corner : frame) : 0;
        // Desfaz a margem de quem nao e mais o alvo
        std::vector<InstanceHandle> old;
        for (auto& kv : pushed) if (kv.first != target) old.push_back(kv.first);
        for (InstanceHandle h : old)
        {
            IFrameworkElement* fe = nodes.count(h) ? Element(h) : nullptr;
            if (fe) { fe->put_Margin(pushed[h]); fe->Release(); }
            pushed.erase(h);
        }
        if (!target) return;
        IFrameworkElement* fe = Element(target);
        if (!fe) return;
        if (!pushed.count(target)) { Thickness o = {}; fe->get_Margin(&o); pushed[target] = o; }
        Thickness o = pushed[target], t = o;
        if (target == corner) t.Left = o.Left + margin; else t.Right = o.Right + margin;
        Thickness now = {}; fe->get_Margin(&now);
        if (!Equal(now, t)) { HRESULT hr = fe->put_Margin(t); Log(target == corner ? L"margem antes do canto" : L"margem na bandeja", hr); }
        fe->Release();
    }

    void ShowAll() { wanted.clear(); margin = 0; Apply(); }

    void Dump(const std::wstring& file)
    {
        FILE* f = nullptr;
        if (_wfopen_s(&f, file.c_str(), L"w, ccs=UTF-8") != 0 || !f) return;
        // Caminho de cada elemento ate a raiz: assim da para ver onde fica cada icone
        for (auto& kv : nodes)
        {
            std::wstring path; InstanceHandle p = kv.second.parent; int guard = 0;
            while (p && guard++ < 60) { auto it = nodes.find(p); if (it == nodes.end()) break; path = it->second.type + (it->second.name.empty() ? L"" : L"#" + it->second.name) + L" > " + path; p = it->second.parent; }
            fwprintf(f, L"%llu\t%s%s%s\t%s\n", (unsigned long long)kv.first, kv.second.type.c_str(), kv.second.name.empty() ? L"" : L"#", kv.second.name.c_str(), path.c_str());
        }
        fclose(f);
    }

    // ---------- Dono: se o Deckline fechar ou travar, tudo volta ----------
    void Watch(DWORD pid)
    {
        if (ownerWait) { UnregisterWaitEx(ownerWait, INVALID_HANDLE_VALUE); ownerWait = nullptr; }
        if (owner) { CloseHandle(owner); owner = nullptr; }
        if (!pid) return;
        owner = OpenProcess(SYNCHRONIZE, FALSE, pid);
        if (owner) RegisterWaitForSingleObject(&ownerWait, owner, [](void*, BOOLEAN) {
            if (current && current->wnd) PostMessageW(current->wnd, WM_APP + 1, 0, 0);
        }, nullptr, INFINITE, WT_EXECUTEONLYONCE);
    }

    // ---------- Janela que recebe os pedidos (na mesma thread da barra) ----------
    void MakeWindow()
    {
        WNDCLASSW c = {}; c.lpfnWndProc = Proc; c.hInstance = g_module; c.lpszClassName = TAP_CLASS;
        RegisterClassW(&c);
        wnd = CreateWindowExW(0, TAP_CLASS, TAP_CLASS, 0, 0, 0, 0, 0, HWND_MESSAGE, nullptr, g_module, nullptr);
    }

    static LRESULT CALLBACK Proc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        if (m == WM_APP + 1 && current) { current->ShowAll(); return 0; }
        if (m == WM_APP + 2 && current) { current->Apply(); return 0; }
        if (m == WM_COPYDATA && current)
        {
            auto cd = (COPYDATASTRUCT*)l;
            std::wstring s((const wchar_t*)cd->lpData, cd->cbData / sizeof(wchar_t));
            while (!s.empty() && s.back() == 0) s.pop_back();
            if (s.rfind(L"esconder:", 0) == 0)
            {
                current->wanted.clear();
                std::wstring rest = s.substr(9); size_t a = 0;
                while (a <= rest.size()) { size_t b = rest.find(L'|', a); if (b == std::wstring::npos) b = rest.size(); if (b > a) current->wanted.push_back(rest.substr(a, b - a)); a = b + 1; }
                current->Apply();
            }
            else if (s.rfind(L"despejar:", 0) == 0) current->Dump(s.substr(9));
            else if (s.rfind(L"margem:", 0) == 0) { current->margin = (std::max)(0.0, _wtof(s.c_str() + 7)); current->Push(); return 1 + (LRESULT)(current->cornerWidth + 0.5); }
            else if (s.rfind(L"dono:", 0) == 0) current->Watch(_wtoi(s.c_str() + 5));
            return 1;
        }
        return DefWindowProcW(h, m, w, l);
    }
};
Tap* Tap::current = nullptr;

class Factory : public IClassFactory
{
public:
    STDMETHODIMP QueryInterface(REFIID id, void** out) override
    {
        if (id == __uuidof(IUnknown) || id == __uuidof(IClassFactory)) { *out = this; return S_OK; }
        *out = nullptr; return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID id, void** out) override
    {
        if (outer) return CLASS_E_NOAGGREGATION;
        Tap* t = new Tap(); HRESULT hr = t->QueryInterface(id, out); t->Release(); return hr;
    }
    STDMETHODIMP LockServer(BOOL) override { return S_OK; }
};
static Factory g_factory;

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID id, void** out)
{
    Log(L"DllGetClassObject", clsid == CLSID_Tap ? S_OK : CLASS_E_CLASSNOTAVAILABLE);
    if (clsid != CLSID_Tap) return CLASS_E_CLASSNOTAVAILABLE;
    return g_factory.QueryInterface(id, out);
}

// Fica carregada ate a barra de tarefas reiniciar: descarregar no meio dos avisos derrubaria o Explorer
extern "C" HRESULT __stdcall DllCanUnloadNow() { return S_FALSE; }

// Dentro do Explorer: pede ao Windows para ligar a ferramenta de inspecao com esta pecinha (fora da thread da barra)
static DWORD WINAPI Start(void* p)
{
    typedef HRESULT(WINAPI* Init)(LPCWSTR, DWORD, LPCWSTR, LPCWSTR, CLSID, LPCWSTR);
    HMODULE xaml = GetModuleHandleW(L"Windows.UI.Xaml.dll");
    if (!xaml) xaml = LoadLibraryExW(L"Windows.UI.Xaml.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
    auto init = xaml ? (Init)GetProcAddress(xaml, "InitializeXamlDiagnosticsEx") : nullptr;
    Log(L"Start", init ? S_OK : E_NOTIMPL);
    if (!init) return 1;
    wchar_t self[MAX_PATH]; GetModuleFileNameW(g_module, self, MAX_PATH);
    wchar_t data[16]; swprintf_s(data, L"%lu", (DWORD)(ULONG_PTR)p);
    HRESULT hr = E_FAIL;
    // A conexao de inspecao se chama VisualDiagConnection<numero>: procura a primeira livre que responde
    for (int i = 1; i <= 100 && FAILED(hr); i++)
    {
        wchar_t endpoint[64]; swprintf_s(endpoint, L"VisualDiagConnection%d", i);
        hr = init(endpoint, GetCurrentProcessId(), L"", self, CLSID_Tap, data);
        Log(endpoint, hr);
        if (hr != HRESULT_FROM_WIN32(ERROR_NOT_FOUND)) break;
    }
    return (DWORD)hr;
}

static UINT InitMessage() { static UINT m = RegisterWindowMessageW(L"DecklineTap.Iniciar"); return m; }
static volatile LONG g_started;

// Gancho de mensagens da thread da barra: e assim que o Windows carrega a pecinha no Explorer
static LRESULT CALLBACK Hook(int code, WPARAM w, LPARAM l)
{
    MSG* m = (MSG*)l;
    if (code >= 0 && m && m->message == InitMessage() && InterlockedExchange(&g_started, 1) == 0)
    {
        HMODULE pin; GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN, (LPCWSTR)&Hook, &pin);
        HANDLE t = CreateThread(nullptr, 0, Start, (void*)m->wParam, 0, nullptr);
        if (t) CloseHandle(t);
    }
    return CallNextHookEx(nullptr, code, w, l);
}

// Chamado pelo Deckline (no processo dele): coloca a pecinha no Explorer e espera ela ficar pronta
extern "C" HRESULT __stdcall Inject(DWORD ownerPid)
{
    if (FindWindowExW(HWND_MESSAGE, nullptr, TAP_CLASS, nullptr)) return S_FALSE;
    HWND tray = FindWindowW(L"Shell_TrayWnd", nullptr);
    if (!tray) return HRESULT_FROM_WIN32(ERROR_NOT_FOUND);
    DWORD tid = GetWindowThreadProcessId(tray, nullptr);
    HHOOK h = SetWindowsHookExW(WH_GETMESSAGE, Hook, g_module, tid);
    if (!h) return HRESULT_FROM_WIN32(GetLastError());
    PostMessageW(tray, InitMessage(), ownerPid, 0);
    HRESULT hr = HRESULT_FROM_WIN32(ERROR_TIMEOUT);
    for (int i = 0; i < 50; i++)
    {
        Sleep(100);
        if (FindWindowExW(HWND_MESSAGE, nullptr, TAP_CLASS, nullptr)) { hr = S_OK; break; }
    }
    UnhookWindowsHookEx(h);
    return hr;
}

BOOL APIENTRY DllMain(HMODULE m, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH) { g_module = m; DisableThreadLibraryCalls(m); }
    return TRUE;
}
