// xinputblock4p.cpp - Substituto do XInputBlock.asi com suporte a multiplos slots
// Bloqueia slots XInput para o GTA e expoe os estados REAIS na shared memory.
//
// Shared memory "GTAXInputBlock" (104 bytes):
//   +0   magic 0x58424C4B ("KLBX")
//   +4   version 3
//   +8   blocked slot bitmap (bit N = slot N bloqueado para o GTA)
//   +12  heartbeat
//   +16  sequence (sequestro para leitura consistente)
//   +20  active players (1..4)
//   +24  XINPUT_STATE slot 0 (20 bytes) - estado real
//   +44  XINPUT_STATE slot 1 (20 bytes)
//   +64  XINPUT_STATE slot 2 (20 bytes)
//   +84  XINPUT_STATE slot 3 (20 bytes)
#include <windows.h>
#include <cstdint>
#include <cstring>
#include <cstdio>

extern "C" {
	static HANDLE g_hMap = NULL;
	static volatile uint8_t* g_pShm = NULL;
	static uint8_t* g_trampGetState = NULL;
	static uint8_t* g_trampGetStateEx = NULL;

	static void Log(const char* msg) {
		char path[MAX_PATH];
		GetTempPathA(MAX_PATH, path);
		strcat_s(path, "xinputblock4p.log");
		FILE* f = fopen(path, "a");
		if (!f) return;
		SYSTEMTIME t;
		GetLocalTime(&t);
		fprintf(f, "[%02d:%02d:%02d.%03d] %s\n", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds, msg);
		fclose(f);
	}

	static uint32_t GetBlockedMask() {
		if (!g_pShm) return 0;
		uint32_t seq0 = *(uint32_t volatile*)(g_pShm + 16);
		uint32_t magic = *(uint32_t volatile*)(g_pShm + 0);
		uint32_t version = *(uint32_t volatile*)(g_pShm + 4);
		uint32_t mask = *(uint32_t volatile*)(g_pShm + 8);
		uint32_t seq1 = *(uint32_t volatile*)(g_pShm + 16);
		if (seq0 != seq1 || magic != 0x58424C4Bu || version < 3u) return 0;
		return mask & 0xFu;
	}

	// Atualiza TODOS os slots na SHM a cada chamada, garantindo estados frescos
	// mesmo para slots bloqueados (que o jogo pode nao consultar).
	static void RefreshAllStates() {
		if (!g_pShm || !g_trampGetState) return;
		typedef uint32_t(__stdcall* Fn)(uint32_t, void*);
		for (uint32_t s = 0; s < 4; s++) {
			uint8_t real[20] = { 0 };
			((Fn)g_trampGetState)(s, real);
			memcpy((void*)(g_pShm + 24 + s * 20), real, 20);
		}
	}

	static uint32_t __stdcall HookedGetState(uint32_t slot, void* pState) {
		if (slot >= 4) {
			typedef uint32_t(__stdcall* Fn)(uint32_t, void*);
			return ((Fn)g_trampGetState)(slot, pState);
		}
		uint32_t mask = GetBlockedMask();
		RefreshAllStates();
		uint8_t real[20];
		memcpy(real, (void*)(g_pShm + 24 + slot * 20), 20);
		// Conectado se dwPacketNumber != 0 (o hook salva o estado real)
		bool connected = (*(uint32_t*)real) != 0u;
		if (mask & (1u << slot)) {
			if (pState) memset(pState, 0, 20);
			return 1167u; // ERROR_DEVICE_NOT_CONNECTED
		}
		if (pState) memcpy(pState, real, 16);
		return connected ? 0u : 1167u;
	}

	static uint32_t __stdcall HookedGetStateEx(uint32_t slot, void* pState) {
		if (slot >= 4) {
			typedef uint32_t(__stdcall* Fn)(uint32_t, void*);
			return ((Fn)g_trampGetStateEx)(slot, pState);
		}
		uint32_t mask = GetBlockedMask();
		RefreshAllStates();
		uint8_t real[20];
		memcpy(real, (void*)(g_pShm + 24 + slot * 20), 20);
		bool connected = (*(uint32_t*)real) != 0u;
		if (mask & (1u << slot)) {
			if (pState) memset(pState, 0, 20);
			return 1167u;
		}
		if (pState) memcpy(pState, real, 20);
		return connected ? 0u : 1167u;
	}

	static void WriteJump(void* target, void* dest, uint8_t* trampoline) {
		const size_t COPY = 32;
		DWORD old = 0;
		VirtualProtect(target, COPY + 16, PAGE_EXECUTE_READWRITE, &old);
		memcpy(trampoline, target, COPY);
		// jmp [rip+0] de volta para target+COPY
		uint8_t back[14] = { 0xFF,0x25,0,0,0,0,0,0,0,0,0,0,0,0 };
		*(uint64_t*)(back + 6) = (uint64_t)((uint8_t*)target + COPY);
		memcpy(trampoline + COPY, back, sizeof(back));
		// jmp [rip+0] para o hook
		uint8_t jmp[14] = { 0xFF,0x25,0,0,0,0,0,0,0,0,0,0,0,0 };
		*(uint64_t*)(jmp + 6) = (uint64_t)dest;
		memcpy(target, jmp, sizeof(jmp));
		FlushInstructionCache(GetCurrentProcess(), target, sizeof(jmp));
		VirtualProtect(target, COPY + 16, old, &old);
	}

	static bool HookFunction(const char* dll, const char* name, uint16_t ordinal, void* hook, uint8_t** tramp) {
		HMODULE mod = GetModuleHandleA(dll);
		if (!mod) mod = LoadLibraryA(dll);
		if (!mod) return false;
		void* target = ordinal ? (void*)GetProcAddress(mod, (LPCSTR)(uintptr_t)ordinal)
			: (void*)GetProcAddress(mod, name);
		if (!target) return false;
		uint8_t* t = (uint8_t*)VirtualAlloc(NULL, 64, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
		if (!t) return false;
		WriteJump(target, hook, t);
		*tramp = t;
		char buf[200];
		snprintf(buf, sizeof(buf), "hooked %s ordinal=%u at %p", name ? name : "ord", ordinal, target);
		Log(buf);
		return true;
	}

	// Thread de heartbeat: atualiza estados mesmo se o jogo nao chamar XInputGetState.
	static DWORD WINAPI HeartbeatThread(LPVOID) {
		while (true) {
			RefreshAllStates();
			Sleep(8);
		}
		return 0;
	}

	static DWORD WINAPI InitThread(LPVOID) {
		Log("xinputblock4p init begin");
		g_hMap = OpenFileMappingA(FILE_MAP_ALL_ACCESS, FALSE, "GTAXInputBlock");
		if (!g_hMap)
			g_hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, NULL, PAGE_READWRITE, 0, 104, "GTAXInputBlock");
		if (g_hMap) {
			g_pShm = (volatile uint8_t*)MapViewOfFile(g_hMap, FILE_MAP_ALL_ACCESS, 0, 0, 104);
			if (g_pShm) {
				memset((void*)g_pShm, 0, 104);
				*(uint32_t volatile*)(g_pShm + 0) = 0x58424C4Bu;
				*(uint32_t volatile*)(g_pShm + 4) = 3u;
				*(uint32_t volatile*)(g_pShm + 8) = 0u;
				*(uint32_t volatile*)(g_pShm + 20) = 1u;
				Log("shared memory OK (104 bytes)");
			} else Log("MapViewOfFile FAILED");
		} else Log("CreateFileMapping FAILED");

		if (!HookFunction("xinput1_4.dll", "XInputGetState", 0, (void*)HookedGetState, &g_trampGetState))
			Log("FAILED to hook XInputGetState");
		if (!HookFunction("xinput1_4.dll", NULL, 100, (void*)HookedGetStateEx, &g_trampGetStateEx))
			Log("FAILED to hook XInputGetStateEx");
		CreateThread(NULL, 0, HeartbeatThread, NULL, 0, NULL);
		Log("init complete");
		return 0;
	}

	BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID) {
		if (reason == DLL_PROCESS_ATTACH) {
			DisableThreadLibraryCalls(hModule);
			CreateThread(NULL, 0, InitThread, NULL, 0, NULL);
		}
		return TRUE;
	}
}
