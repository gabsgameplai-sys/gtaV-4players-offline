using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using NativeUI;
using SharpDX.DirectInput;

namespace TwoPlayer;

public partial class Main : Script
{
	private struct XINPUT_GAMEPAD
	{
		public ushort wButtons;

		public byte bLeftTrigger;

		public byte bRightTrigger;

		public short sThumbLX;

		public short sThumbLY;

		public short sThumbRX;

		public short sThumbRY;
	}

	private struct XINPUT_STATE
	{
		public uint dwPacketNumber;

		public XINPUT_GAMEPAD Gamepad;
	}

	public enum AimMode
	{
		LockOn,
		FreeAim
	}

	public enum MovementMode
	{
		Rotating,
		Alternative,
		SA
	}

	private enum DrivingMode
	{
		Classic,
		Alternative
	}

	public enum IndicatorMode
	{
		Disabled,
		OnlyTwo,
		Both
	}

	private const float AimingRotationSpeedMultiplier = 0.5f;

	private const double WEAPON_HOLD_THRESHOLD = 0.3;

	private const uint ERROR_SUCCESS_XI = 0u;

	private const uint ERROR_DEVICE_NOT_CONNECTED_XI = 1167u;

	private const string XINPUT_SHM_NAME = "GTAXInputBlock";

	private const uint XINPUT_SHM_MAGIC = 1480739915u;

	private const uint XINPUT_SHM_VERSION = 2u;

	private const uint XINPUT_SHM_SIZE = 20u;

	private const int CONTROLLER_INDEX = 1;

	private const int JUMP_BLOCK_DURATION = 600;

	private const int JUMP_COOLDOWN = 800;

	private const float FREE_AIM_YAW_SPEED = 140f;

	private const float FREE_AIM_PITCH_SPEED = 80f;

	private const float FREE_AIM_PITCH_MIN = -40f;

	private const float FREE_AIM_PITCH_MAX = 30f;

	private const float FREE_AIM_DISTANCE = 120f;

	private const float AIM_YAW_THRESHOLD = 2f;

	private const float AIM_PITCH_THRESHOLD = 2f;

	private const double doublePressInterval = 0.5;

	private const float MAX_TARGET_DISTANCE = 50f;

	private const float CAM_ROTATE_SPEED = 120f;

	private const float CAM_PITCH_SPEED = 80f;

	private const float CAM_PITCH_MIN = -60f;

	private const float CAM_PITCH_MAX = 25f;

	private const float DEADZONE = 0.4f;

	private const float DEADZONE_TRIGGER = 0.3f;

	private const float RESPONSE_CURVE = 1.5f;

	private const float MAX_WHEELIE_PITCH = 18f;

	private const float MAX_STOPPIE_PITCH = -12f;

	private const float MAX_CAR_PITCH_AIR = 25f;

	private const float PITCH_SMOOTHING = 6f;

	private const float MIN_MOMENTUM_SPEED = 5f;

	private const float FILTER_SMOOTHING = 0.3f;

	private bool isFirstTime = true;

	private string ModName = "Offline CO-OP";

	private string Developer = "AlexDevilish";

	private string Version = "V1.9";

	private Ped spawnedPed;

	private int p2CamHandle;

	private bool isFirstPerson;

	private bool isTopDownView;

	private bool aimCrosshairEnabled = true;

	private ScriptSettings settings;

	private string settingsFilePath = "scripts\\OfflineCoop.ini";

	private bool PlayerTwoExists;

	private float MoveSpeed = 0.5f;

	private bool isPistolEquipped;

	private bool isPassenger;

	private bool isDriving;

	private bool isRunning;

	private bool steerLeft;

	private bool steerRight;

	private bool wasControllerAccelerating;

	private bool isCrouching;

	private bool isAlternativeDrivingMode;

	private WeaponHash currentEquippedWeapon = unchecked((WeaponHash)(-1569615261));

	private List<WeaponHash> ownedWeapons = new List<WeaponHash>();

	private int weaponCycleIndex;

	private bool isWeaponBtnHeld;

	private bool isWeaponHolstered;

	private DateTime weaponBtnPressTime = DateTime.MinValue;

	private string lastSelectedModel = "PLAYER_ZERO";

	private IntPtr hMapFile = IntPtr.Zero;

	private IntPtr pSharedMem = IntPtr.Zero;

	private IntPtr hXInputMapFile = IntPtr.Zero;

	private IntPtr pXInputSharedMem = IntPtr.Zero;

	private int currentXInputBlockedSlot = -1; // bitmap de slots bloqueados (-1 = nenhum)

	// Slot XInput fisico usado pelo P2 (para nao conflitar com P3/P4)
	private static int p2GamepadSlot = -1;

	// InstanceGuid do controle do P2 (para nao usar o mesmo device no P3/P4)
	private static Guid p2ControllerInstanceGuid = Guid.Empty;

	// InstanceGuid do controle do P1 (gamepad nativo do jogo / XInput slot 0).
	// Nunca deve ser atribuido a P2/P3/P4.
	private static Guid p1ControllerInstanceGuid = Guid.Empty;

	private uint xinputHeartbeat;

	private DirectInput directInput;

	private Joystick controller;

	private bool isControllerConnected;

	private JoystickState controllerState;

	private JoystickState previousControllerState;

	private int selectedControllerIndex = -1;

	private bool controllerSelectionMode;

	private UIMenu controllerSelectionMenu;

	private List<DeviceInstance> availableControllers = new List<DeviceInstance>();

	private Guid selectedControllerProductGuid = Guid.Empty;

	private int lastControllerReconnectCheck;

	private List<int> collectedCorpses = new List<int>();

	private bool isRagdoll;

	private bool isAttached;

	private int ropeHandle = -1;

	private bool pendingClimbCheck;

	private int climbCheckStartTime;

	private bool isJumping;

	private int jumpStartTime;

	private int lastJumpTime = -9999;

	private Vehicle attachedVehicle;

	private List<Ped> nearbyPeds = new List<Ped>();

	private int currentPedIndex = -1;

	private bool LaserAim;

	private bool isShooting;

	private AimMode currentAimMode = AimMode.FreeAim;

	private UIMenuListItem aimModeItem;

	private float freeAimYaw;

	private float freeAimPitch;

	private bool isFreeAiming;

	private bool wasLBHeldFreeAim;

	private bool freeAimRBHeld;

	private bool freeAimWasRBHeld;

	private bool freeAimShootTaskActive;

	private float lastIssuedAimYaw;

	private float lastIssuedAimPitch;

	private bool showPedStats;

	private DateTime lastKeyPressTime = DateTime.MinValue;

	private int transitionDelay = 280;

	private DateTime lastTransitionTime;

	// Auto-respawn (10s) para P1/P2
	private int p1DeathTime = -1;
	private int p2DeathTime = -1;
	private const int RESPAWN_DELAY_MS = 10000;
	private int p1ArrestTime = -1;
	private int p2ArrestTime = -1;
	private const int ARREST_RESPAWN_DELAY_MS = 15000;

	private bool isTransitioning;

	private bool isPlayerEnteringAsPassenger;

	private int keyPressStartTime;

	private List<Ped> nearbyTargets = new List<Ped>();

	private int currentTargetIndex;

	private bool isTargetSwitching;

	private bool isPlayerEnemy;

	private Blip pedBlip;

	private MemoryMappedFile sharedMemory;

	private MemoryMappedViewAccessor accessor;

	private int activeCamInEngine = 1;

	private MenuPool menuPool;

	private UIMenu mainMenu;

	private UIMenu animalModelsMenu;

	private UIMenu missionCharactersMenu;

	private UIMenu servicesMenu;

	private UIMenu pedsMenu;

	private UIMenu gangsMenu;

	private UIMenu legendsMenu;

	private UIMenu modelsMenu;

	private UIMenuListItem modelNameInput;

	private UIMenuListItem pedStatsItem;

	private int screenX = 10;

	private int screenY = 10;

	private int lineHeight = 20;

	private UIMenu appearanceMenu;

	private UIMenuListItem appearanceOptionsItem;

	private UIMenuListItem skinItem;

	private UIMenuListItem topItem;

	private UIMenuListItem bottomItem;

	private UIMenuListItem feetItem;

	private UIMenuListItem glovesItem;

	private UIMenuListItem accessoriesItem;

	private UIMenuListItem secondTopItem;

	private UIMenuListItem hairItem;

	private UIMenuListItem beardItem;

	private UIMenuListItem decalsItem;

	private UIMenuListItem teethItem;

	private UIMenuListItem objectItem;

	private UIMenuListItem compItem;

	private UIMenuListItem saveOutfitItem;

	private UIMenuListItem loadOutfitItem;

	private bool hasLoggedSharedMemError;

	private UIMenu emotesMenu;

	private UIMenuListItem changeWeaponItem;

	private UIMenu weaponsMenu;

	private List<UIMenu> weaponCategoryMenus = new List<UIMenu>();

	private UIMenuListItem invincibilityToggleItem;

	private UIMenuListItem laserToggleItem;

	private UIMenuListItem movementModeToggleItem;

	private UIMenuListItem animationOptionsItem;

	private UIMenuListItem drivingModeToggleItem;

	private MovementMode currentMovementMode;

	private DrivingMode currentDrivingMode;

	private UIMenu indicatorsMenu;

	private UIMenuListItem indicatorModeItem;

	private UIMenuListItem indicator1ColorItem;

	private UIMenuListItem indicator2ColorItem;

	private IndicatorMode currentIndicatorMode;

	private int indicator1ColorR = 255;

	private int indicator1ColorG;

	private int indicator1ColorB;

	private int indicator2ColorR;

	private int indicator2ColorG;

	private int indicator2ColorB = 255;

	private List<string> legendsModels;

	private List<string> animalModels;

	private List<string> missionCharacterModels;

	private List<string> servicesModels;

	private List<string> pedsModels;

	private List<string> gangsModels;

	private bool isAiming;

	private bool isPedCameraActive;

	private Vector3 cameraRotation;

	private Vector3 cameraOffset = new Vector3(0f, -1.7f, 0.6f);

	private float smoothedCameraHeading;

	private float camYaw;

	private float camPitch = -10f;

	private float leftStickX;

	private float leftStickY;

	private float rightStickX;

	private float rightStickY;

	private float leftTrigger;

	private float rightTrigger;

	private bool isOnBike;

	private float currentVehiclePitch;

	private float leftStickFilterX;

	private float leftStickFilterY;

	private float rightStickFilterX;

	private float rightStickFilterY;

	private bool isFocusOnPlayerTwo;

	private bool kKeyPressed;

	private bool isNumPad8Pressed;

	private bool isNumPad2Pressed;

	private bool isNumPad4Pressed;

	private bool isNumPad6Pressed;

	private bool isNumPad7Pressed;

	private bool isNumPad3Pressed;

	private bool isNumPad9Pressed;

	private bool isNumPad5Pressed;

	private bool isDecimalPressed;

	private bool isNumPadMinusPressed;

	private bool isNumPadPlusPressed;

	private bool isNumPadDividePressed;

	private static readonly IntPtr INVALID_HANDLE_VALUE = (IntPtr)(-1);

	private Vector3 lastAimTarget = Vector3.Zero;

	private Vector2 lastMoveDir = Vector2.Zero;

	private bool lastFreeAimRBHeld;

	private bool wasTaxiing;

	private float planePhysicsSpeed;

	private bool planeAvoidanceSet;

	private bool aimMoveActive;

	private float aimBlend;

	private static readonly Dictionary<WeaponHash, string> knownWeaponCategories = new Dictionary<WeaponHash, string>
	{
		{
			unchecked((WeaponHash)(-1716189206)),
			"Melee"
		},
		{
			(WeaponHash)1737195953,
			"Melee"
		},
		{
			(WeaponHash)1317494643,
			"Melee"
		},
		{
			unchecked((WeaponHash)(-1786099057)),
			"Melee"
		},
		{
			unchecked((WeaponHash)(-2067956739)),
			"Melee"
		},
		{
			(WeaponHash)1141786504,
			"Melee"
		},
		{
			unchecked((WeaponHash)(-102323637)),
			"Melee"
		},
		{
			unchecked((WeaponHash)(-1834847097)),
			"Melee"
		},
		{
			unchecked((WeaponHash)(-102973651)),
			"Melee"
		},
		{
			unchecked((WeaponHash)(-581044007)),
			"Melee"
		},
		{
			unchecked((WeaponHash)(-538741184)),
			"Melee"
		},
		{
			unchecked((WeaponHash)(-1810795771)),
			"Melee"
		},
		{
			(WeaponHash)419712736,
			"Melee"
		},
		{
			(WeaponHash)453432689,
			"Pistols"
		},
		{
			(WeaponHash)1593441988,
			"Pistols"
		},
		{
			(WeaponHash)584646201,
			"Pistols"
		},
		{
			unchecked((WeaponHash)(-1716589765)),
			"Pistols"
		},
		{
			unchecked((WeaponHash)(-1076751822)),
			"Pistols"
		},
		{
			unchecked((WeaponHash)(-771403250)),
			"Pistols"
		},
		{
			(WeaponHash)137902532,
			"Pistols"
		},
		{
			unchecked((WeaponHash)(-598887786)),
			"Pistols"
		},
		{
			(WeaponHash)324215364,
			"SMGs"
		},
		{
			(WeaponHash)736523883,
			"SMGs"
		},
		{
			unchecked((WeaponHash)(-270015777)),
			"SMGs"
		},
		{
			(WeaponHash)171789620,
			"SMGs"
		},
		{
			unchecked((WeaponHash)(-619010992)),
			"SMGs"
		},
		{
			unchecked((WeaponHash)(-1074790547)),
			"Rifles"
		},
		{
			unchecked((WeaponHash)(-2084633992)),
			"Rifles"
		},
		{
			unchecked((WeaponHash)(-1357824103)),
			"Rifles"
		},
		{
			(WeaponHash)2132975508,
			"Rifles"
		},
		{
			unchecked((WeaponHash)(-1063057011)),
			"Rifles"
		},
		{
			(WeaponHash)487013001,
			"Shotguns"
		},
		{
			(WeaponHash)2017895192,
			"Shotguns"
		},
		{
			unchecked((WeaponHash)(-494615257)),
			"Shotguns"
		},
		{
			unchecked((WeaponHash)(-1654528753)),
			"Shotguns"
		},
		{
			(WeaponHash)984333226,
			"Shotguns"
		},
		{
			(WeaponHash)100416529,
			"Sniper Rifles"
		},
		{
			(WeaponHash)205991906,
			"Sniper Rifles"
		},
		{
			unchecked((WeaponHash)(-952879014)),
			"Sniper Rifles"
		},
		{
			(WeaponHash)1119849093,
			"Heavy Weapons"
		},
		{
			unchecked((WeaponHash)(-1568386805)),
			"Heavy Weapons"
		},
		{
			(WeaponHash)1834241177,
			"Heavy Weapons"
		},
		{
			unchecked((WeaponHash)(-1312131151)),
			"Heavy Weapons"
		},
		{
			(WeaponHash)1672152130,
			"Heavy Weapons"
		},
		{
			(WeaponHash)1198879012,
			"Heavy Weapons"
		},
		{
			unchecked((WeaponHash)(-1813897027)),
			"Throwables"
		},
		{
			(WeaponHash)741814745,
			"Throwables"
		},
		{
			unchecked((WeaponHash)(-1420407917)),
			"Throwables"
		},
		{
			(WeaponHash)615608432,
			"Throwables"
		},
		{
			unchecked((WeaponHash)(-1169823560)),
			"Throwables"
		},
		{
			unchecked((WeaponHash)(-37975472)),
			"Throwables"
		},
		{
			(WeaponHash)911657153,
			"Miscellaneous"
		},
		{
			unchecked((WeaponHash)(-1951375401)),
			"Miscellaneous"
		}
	};

	private int lastSavedMoney = -1;

	private int lastMoneySaveTime;

	[DllImport("kernel32.dll")]
	private static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);

	[DllImport("kernel32.dll")]
	private static extern IntPtr MapViewOfFile(IntPtr hObj, uint access, uint hi, uint lo, uint bytes);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern IntPtr CreateFileMapping(IntPtr hFile, IntPtr lpAttributes, uint flProtect, uint dwMaximumSizeHigh, uint dwMaximumSizeLow, string lpName);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool UnmapViewOfFile(IntPtr lpBaseAddress);

	[DllImport("xinput1_4.dll", EntryPoint = "#100")]
	private static extern uint XInputGetStateEx(uint dwUserIndex, out XINPUT_STATE pState);

	[DllImport("xinput1_4.dll")]
	private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

	public Main()
	{
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Unknown result type (might be due to invalid IL or missing references)
		//IL_016d: Unknown result type (might be due to invalid IL or missing references)
		//IL_017e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0183: Unknown result type (might be due to invalid IL or missing references)
		//IL_0189: Unknown result type (might be due to invalid IL or missing references)
		//IL_018e: Unknown result type (might be due to invalid IL or missing references)
		menuPool = new MenuPool();
		mainMenu = new UIMenu(ModName + " " + Version, "By ~r~" + Developer + "~s~");
		menuPool.Add(mainMenu);
		controllerSelectionMenu = new UIMenu("Controller Selection", "Select controller for Player 2");
		menuPool.Add(controllerSelectionMenu);
		AddMenuItems();
		menuPool.RefreshIndex();
		((Script)this).Tick += OnTick;
		((Script)this).Aborted += OnAborted;
		((Script)this).KeyDown += OnKeyDown;
		((Script)this).KeyUp += OnKeyUp;
		this.Interval = 0;
		LoadSettings();
		InitMultiPlayer();
		InitializeController();
		InitXInputBlockMemory();
		InitSplitScreenMemory();
		AutoAssignPlayerControllers();
	}

	private void OnAborted(object sender, EventArgs e)
	{
		ClearExtraPlayerState();
		p2ControllerInstanceGuid = Guid.Empty;
		p1ControllerInstanceGuid = Guid.Empty;
		currentXInputBlockedSlot = -1;
		WriteXInputBlockMask(0);
		if (pXInputSharedMem != IntPtr.Zero)
		{
			UnmapViewOfFile(pXInputSharedMem);
			pXInputSharedMem = IntPtr.Zero;
		}
		if (hXInputMapFile != IntPtr.Zero)
		{
			CloseHandle(hXInputMapFile);
			hXInputMapFile = IntPtr.Zero;
		}
		if (accessor != null)
		{
			accessor.Dispose();
			accessor = null;
		}
		if (sharedMemory != null)
		{
			sharedMemory.Dispose();
			sharedMemory = null;
		}
	}

	// Atribui os controles fisicos automaticamente por ordem:
	//   controle 1 -> P1 (usado nativamente pelo jogo via XInput slot 0)
	//   controle 2 -> P2 (mod, via DirectInput)
	//   controle 3 -> P3 (mod, via DirectInput)
	//   controle 4 -> P4 (mod, via DirectInput)
	// Isso evita que o mesmo controle mova dois jogadores.
	private void AutoAssignPlayerControllers()
	{
		try
		{
			using (DirectInput di = new DirectInput())
			{
				List<DeviceInstance> pads = new List<DeviceInstance>();
				IList<DeviceInstance> gamepads = di.GetDevices(DeviceType.Gamepad, DeviceEnumerationFlags.AllDevices);
				IList<DeviceInstance> joysticks = di.GetDevices(DeviceType.Joystick, DeviceEnumerationFlags.AllDevices);
				pads.AddRange(gamepads);
				pads.AddRange(joysticks);

				availableControllers.Clear();
				availableControllers.AddRange(pads);

				if (pads.Count == 0)
				{
					UI.Notify("~y~Auto-controles: nenhum gamepad detectado. Use o teclado.");
					return;
				}

				// Controle 0 fica com o P1 (jogo). Nunca vai para P2/P3/P4.
				p1ControllerInstanceGuid = pads[0].InstanceGuid;

				if (pads.Count >= 2)
				{
					selectedControllerIndex = 1;
					ConnectToSelectedController();
					UI.Notify("~g~Auto-controles:~s~ P1=" + pads[0].ProductName +
						" | P2=" + pads[1].ProductName +
						(pads.Count > 2 ? " | P3=" + pads[2].ProductName : ""));
				}
				else
				{
					UI.Notify("~y~Auto-controles: apenas 1 gamepad. P2/P3 via teclado.");
				}
			}
		}
		catch (Exception ex)
		{
			UI.Notify("Auto-controles falhou: " + ex.Message);
		}
	}

	private void InitializeController()
	{
		try
		{
			directInput = new DirectInput();
			UI.Notify("Use menu to select Controller.");
		}
		catch (Exception ex)
		{
			UI.Notify("DirectInput initialization error: " + ex.Message);
			isControllerConnected = false;
		}
	}

	private void InitXInputBlockMemory()
	{
		try
		{
			string proto = settings.GetValue("Options", "XInputBlockProtocol", "2");
			int p;
			if (int.TryParse(proto, out p) && (p == 2 || p == 3)) xinputBlockProtocol = p;
		}
		catch { xinputBlockProtocol = 2; }

		// Tenta abrir o SHM criado pelo XInputBlock4P (104 bytes). Se nao existir, cria.
		hXInputMapFile = OpenFileMapping(983071u, inherit: false, "GTAXInputBlock");
		if (hXInputMapFile == IntPtr.Zero)
		{
			hXInputMapFile = CreateFileMapping(INVALID_HANDLE_VALUE, IntPtr.Zero, 4u, 0u, 104u, "GTAXInputBlock");
		}
		if (hXInputMapFile == IntPtr.Zero)
		{
			UI.Notify("XInputBlock: failed to create shared memory");
			return;
		}
		pXInputSharedMem = MapViewOfFile(hXInputMapFile, 983071u, 0u, 0u, 104u);
		if (pXInputSharedMem == IntPtr.Zero)
		{
			UI.Notify("XInputBlock: failed to map view");
		}
		else
		{
			WriteXInputBlockMask(0);
		}
	}

	// Escrita de bloqueio XInput.
	// Compatibilidade:
	// - XInputBlock.asi antigo (v2): espera +4=2 e +8 = slot unico (-1/0..3)
	// - XInputBlock4P.asi novo (v3): espera +4=3 e +8 = bitmap de slots bloqueados
	// Como nao da para detectar o ASI com seguranca aqui, usamos modo compativel por padrao:
	// bloqueia APENAS o slot do P2 no formato v2 (funciona com o ASI antigo, que e o instalado).
	// Se XInputBlock4P v3 estiver instalado, o menu "Aplicar controles..." pode ser usado apos trocar
	// para o modo bitmap (configuravel via INI: XInputBlockProtocol=3).
	private int xinputBlockProtocol = 2; // 2=slot unico (compativel), 3=bitmap (XInputBlock4P)
	private void WriteXInputBlockMask(int mask)
	{
		if (pXInputSharedMem == IntPtr.Zero) return;
		mask &= 0xF;
		xinputHeartbeat++;
		IntPtr seqPtr = pXInputSharedMem + 16;
		IntPtr magicPtr = pXInputSharedMem + 0;
		IntPtr verPtr = pXInputSharedMem + 4;
		IntPtr dataPtr = pXInputSharedMem + 8; // slot (v2) ou mask (v3)
		IntPtr hbPtr = pXInputSharedMem + 12;
		IntPtr playersPtr = pXInputSharedMem + 20;
		int seq = 0;
		try { seq = Marshal.ReadInt32(seqPtr); } catch { seq = 0; }
		Marshal.WriteInt32(seqPtr, seq + 1);
		Marshal.WriteInt32(magicPtr, 1480739915); // KLBX

		if (xinputBlockProtocol >= 3)
		{
			Marshal.WriteInt32(verPtr, 3); // v3 bitmap protocol (requires XInputBlock4P.asi)
			Marshal.WriteInt32(dataPtr, mask);
		}
		else
		{
			// v2 compat: bloqueia somente P2 (um slot). Isso evita quebrar o ASI antigo.
			int p2Slot = p2GamepadSlot;
			if (p2Slot < -1 || p2Slot > 3) p2Slot = -1;
			Marshal.WriteInt32(verPtr, 2);
			Marshal.WriteInt32(dataPtr, p2Slot);
		}

		Marshal.WriteInt32(hbPtr, (int)xinputHeartbeat);
		try { Marshal.WriteInt32(playersPtr, numPlayers); } catch { }
		Marshal.WriteInt32(seqPtr, seq + 2);
	}

	// Compat antiga (1 slot).
	private void WriteXInputBlockState(int slot)
	{
		if (slot < 0 || slot > 3) { WriteXInputBlockMask(0); return; }
		// atualiza p2GamepadSlot para fallback v2 e tambem suporta v3 bitmap
		p2GamepadSlot = slot;
		WriteXInputBlockMask(1 << slot);
	}

	private List<int> GetConnectedXInputSlots()
	{
		List<int> list = new List<int>();
		try
		{
			for (uint num = 0u; num < 4; num++)
			{
				if (XInputGetState(num, out var _) == 0)
				{
					list.Add((int)num);
				}
			}
		}
		catch
		{
		}
		return list;
	}

	// Bloqueio XInput para 3-4 players.
	// Com XInputBlock4P (v3) usamos BITMAP (+8): bloqueia P2/P3/P4 e deixa P1 livre.
	// Com XInputBlock.asi antigo (v2, 1 slot) caimos em fallback: bloqueia so P2.
	// Modelo customizado (ex.: Bummy convertido para GTA V .yft/.ytd)
	private string bummyModelName = "bummy";
	private bool autoApplyBummyOnSpawn = false;

	private int manualP2XInputSlot = -999; // -999 = auto (P2)
	private int[] manualExtraXInputSlots = new int[MAX_EXTRA] { -999, -999 }; // P3,P4 (-999 auto)

	private int ComputeExtraXInputSlot(int extraIndex, List<int> connected, int p2Slot)
	{
		if (extraIndex < 0 || extraIndex >= MAX_EXTRA) return -1;
		int manual = manualExtraXInputSlots[extraIndex];
		if (manual >= -1 && manual <= 3) return manual;
		HashSet<int> used = new HashSet<int>();
		used.Add(0); // P1
		if (p2Slot >= 0) used.Add(p2Slot);
		for (int i = 0; i < MAX_EXTRA; i++)
		{
			if (i == extraIndex) continue;
			int m = manualExtraXInputSlots[i];
			if (m >= 0 && m <= 3) used.Add(m);
		}
		int preferred = (extraIndex == 0) ? 2 : 3;
		if (connected.Contains(preferred) && !used.Contains(preferred)) return preferred;
		foreach (int s in connected)
		{
			if (!used.Contains(s)) return s;
		}
		return -1;
	}

	private int GetDesiredXInputBlockMask(List<int> connected, out int p2Slot, out int p3Slot, out int p4Slot)
	{
		p2Slot = -1; p3Slot = -1; p4Slot = -1;
		if (connected == null || connected.Count == 0) return 0;

		if (manualP2XInputSlot >= -1 && manualP2XInputSlot <= 3)
			p2Slot = manualP2XInputSlot;
		else
			p2Slot = connected.Contains(1) ? 1 : (connected.Count >= 2 ? connected[1] : connected[0]);

		p3Slot = (numPlayers >= 3) ? ComputeExtraXInputSlot(0, connected, p2Slot) : -1;
		p4Slot = (numPlayers >= 4) ? ComputeExtraXInputSlot(1, connected, p2Slot) : -1;

		if (p4Slot >= 0 && p4Slot == p3Slot)
		{
			p4Slot = -1;
			foreach (int s in connected)
			{
				if (s != 0 && s != p2Slot && s != p3Slot) { p4Slot = s; break; }
			}
		}

		int mask = 0;
		if (p2Slot >= 0 && p2Slot <= 3) mask |= (1 << p2Slot);
		if (p3Slot >= 0 && p3Slot <= 3) mask |= (1 << p3Slot);
		if (p4Slot >= 0 && p4Slot <= 3) mask |= (1 << p4Slot);
		return mask & 0xF;
	}

	private bool TryAutoDetectAndBlockP2Slot()
	{
		List<int> connectedXInputSlots = GetConnectedXInputSlots();
		if (connectedXInputSlots.Count == 0)
		{
			UI.Notify("Auto-detect: no XInput controller found.");
			return false;
		}
		int p2Slot, p3Slot, p4Slot;
		int mask = GetDesiredXInputBlockMask(connectedXInputSlots, out p2Slot, out p3Slot, out p4Slot);
		p2GamepadSlot = p2Slot;
		currentXInputBlockedSlot = mask; // bitmap desejada (v3) / base para fallback v2
		WriteXInputBlockMask(mask);
		if (xinputBlockProtocol >= 3)
		{
			UI.Notify("~b~XInput:~s~ " + string.Join(",", connectedXInputSlots) + " | ~y~Bloq P2=" + p2Slot + (numPlayers >= 3 ? " P3=" + p3Slot : "") + (numPlayers >= 4 ? " P4=" + p4Slot : "") + "~s~ (v3)");
		}
		else
		{
			UI.Notify("~b~XInput:~s~ " + string.Join(",", connectedXInputSlots) + " | ~y~Bloq P2=" + p2Slot + "~s~ (compat v2; P3/P4 podem mexer P1 sem XInputBlock4P)");
		}
		return true;
	}

	private void SwapP2XInputBlockedSlot()
	{
		List<int> slots = GetConnectedXInputSlots();
		if (slots.Count < 2)
		{
			UI.Notify("~y~Precisa de 2 controles XInput conectados para trocar.");
			return;
		}
		int cur = (manualP2XInputSlot >= -1 && manualP2XInputSlot <= 3) ? manualP2XInputSlot : p2GamepadSlot;
		int idx = slots.IndexOf(cur);
		manualP2XInputSlot = slots[(idx + 1 + slots.Count) % slots.Count];
		TryAutoDetectAndBlockP2Slot();
		UI.Notify("~g~Slot P2 trocado para " + manualP2XInputSlot + ".");
	}

	private void SwapP3XInputBlockedSlot()
	{
		List<int> slots = GetConnectedXInputSlots();
		if (slots.Count < 3 || numPlayers < 3)
		{
			UI.Notify("~y~Precisa de 3 controles XInput e NumPlayers>=3.");
			return;
		}
		int cur = manualExtraXInputSlots[0];
		if (cur < 0 || cur > 3) cur = -1;
		int idx = slots.IndexOf(cur);
		manualExtraXInputSlots[0] = slots[(idx + 1 + slots.Count) % slots.Count];
		TryAutoDetectAndBlockP2Slot();
		UI.Notify("~g~Slot P3 trocado para " + manualExtraXInputSlots[0] + ".");
	}

	private void SwapP4XInputBlockedSlot()
	{
		List<int> slots = GetConnectedXInputSlots();
		if (slots.Count < 4 || numPlayers < 4)
		{
			UI.Notify("~y~Precisa de 4 controles XInput e NumPlayers=4.");
			return;
		}
		int cur = manualExtraXInputSlots[1];
		if (cur < 0 || cur > 3) cur = -1;
		int idx = slots.IndexOf(cur);
		manualExtraXInputSlots[1] = slots[(idx + 1 + slots.Count) % slots.Count];
		TryAutoDetectAndBlockP2Slot();
		UI.Notify("~g~Slot P4 trocado para " + manualExtraXInputSlots[1] + ".");
	}

	// Le o estado de um slot via XInputGetState (slots extras nao sao bloqueados).
	private bool ReadRealXInputState(int slot, out XINPUT_STATE state)
	{
		state = default(XINPUT_STATE);
		if (slot < 0 || slot > 3) return false;
		try
		{
			return XInputGetState((uint)slot, out state) == 0u;
		}
		catch
		{
			return false;
		}
	}

	private void OnTick(object sender, EventArgs e)
	{
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Invalid comparison between Unknown and I4
		//IL_03a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_03bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0566: Unknown result type (might be due to invalid IL or missing references)
		//IL_056b: Unknown result type (might be due to invalid IL or missing references)
		//IL_056e: Unknown result type (might be due to invalid IL or missing references)
		menuPool.ProcessMenus();
		UpdateExtraPlayers();
		UpdateExtraGamepads();
		UpdateExtraBlips();
		SyncP2VitalsWithP1();
		HandleAutoRespawns();
		HandleExtraAutoRespawns();
		ApplyCoopRelationsAndPoliceSafety();
		if (activeSecondaryIndex == -1)
		{
			activeCamHandle = p2CamHandle;
		}
		CheckControllerConnection();
		if (currentXInputBlockedSlot >= 0)
		{
			// currentXInputBlockedSlot agora guarda mascara de bits (v3). Se valor for 0-3 legado, WriteXInputBlockState converte.
			if (currentXInputBlockedSlot <= 3)
				WriteXInputBlockState(currentXInputBlockedSlot);
			else
				WriteXInputBlockMask(currentXInputBlockedSlot);
		}
		else
		{
			// manter heartbeat/estado do protocolo atualizado
			WriteXInputBlockMask(0);
		}
		if (isControllerConnected && controller != null && !controllerSelectionMenu.Visible)
		{
			try
			{
				UpdateControllerState();
				HandleControllerInput();
				if (currentAimMode == AimMode.FreeAim && controllerState != null && controllerState.Buttons[4] && (Entity)(object)spawnedPed != (Entity)null)
				{
					WeaponHash val = (WeaponHash)Function.Call<int>((Hash)751455270629331523L, spawnedPed);
					if ((int)val != -1569615261)
					{
						UpdateFreeAim();
					}
				}
			}
			catch (Exception)
			{
				isControllerConnected = false;
				if (controller != null)
				{
					try
					{
						controller.Unacquire();
					}
					catch
					{
					}
					try
					{
						controller.Dispose();
					}
					catch
					{
					}
					controller = null;
				}
				currentXInputBlockedSlot = -1;
				WriteXInputBlockMask(0);
				UI.Notify("Controller Disconnected");
			}
		}
		if (isFirstTime)
		{
			UI.Notify(ModName + " " + Version + " by ~r~" + Developer + "~s~ Loaded. Press ~b~N~s~ or ~b~Start~s~ to spawn. Press ~b~PageUp~s~ To Open Menu.");
			isFirstTime = false;
		}
		if (!((Entity)(object)spawnedPed != (Entity)null))
		{
			return;
		}
		if (currentIndicatorMode != IndicatorMode.Disabled)
		{
			DrawIndicators();
		}
		CheckMoneyPickup();
		if (showPedStats)
		{
			ShowPedStats();
		}
		if ((isNumPad5Pressed || (controllerState != null && controllerState.Buttons[8])) && !spawnedPed.IsInVehicle())
		{
			Function.Call((Hash)602347721261201873L, spawnedPed, 1.1f);
		}
		if (pendingClimbCheck && Game.GameTime - climbCheckStartTime >= 100)
		{
			pendingClimbCheck = false;
			if (!Function.Call<bool>((Hash)6046306041128281635L, spawnedPed))
			{
				Jump();
			}
		}
		if (((Entity)spawnedPed).Health < ((Entity)spawnedPed).MaxHealth)
		{
			if (((Entity)spawnedPed).Health < 130)
			{
				Function.Call(unchecked(unchecked((Hash)(-5797657820774978577L))), spawnedPed, "move_injured_generic", 1);
			}
			else
			{
				Function.Call(unchecked(unchecked((Hash)(-6164042450715612628L))), spawnedPed, 0.25f);
			}
			if (!((Entity)spawnedPed).IsDead)
			{
				if (Game.GameTime % 45 == 0)
				{
					((Entity)spawnedPed).Health = Math.Min(((Entity)spawnedPed).Health + 1, ((Entity)spawnedPed).MaxHealth);
				}
			}
			else
			{
				UI.Notify("Player 2 Died");
			}
		}
		if (spawnedPed.IsRagdoll)
		{
			isRagdoll = true;
		}
		else
		{
			isRagdoll = false;
		}
		if (LaserAim && isAiming && nearbyTargets.Count > 0 && currentTargetIndex >= 0 && currentTargetIndex < nearbyTargets.Count)
		{
			Ped val2 = nearbyTargets[currentTargetIndex];
			if ((Entity)(object)val2 != (Entity)null && ((Entity)val2).Exists())
			{
				DrawLaserSight(spawnedPed, val2);
			}
		}
		if (spawnedPed.IsInVehicle())
		{
			Vehicle currentVehicle = spawnedPed.CurrentVehicle;
			if ((Entity)(object)currentVehicle != (Entity)null && ((Entity)currentVehicle).Exists())
			{
				Model model = ((Entity)currentVehicle).Model;
				int num;
				if (!model.IsBike)
				{
					Model model2 = ((Entity)currentVehicle).Model;
					num = (model2.IsBicycle ? 1 : 0);
				}
				else
				{
					num = 1;
				}
				isOnBike = (byte)num != 0;
				if ((Entity)(object)currentVehicle.Driver == (Entity)(object)spawnedPed)
				{
					isDriving = true;
					isPassenger = false;
					DrivePed();
				}
				else
				{
					isDriving = false;
					isPassenger = true;
				}
			}
		}
		else
		{
			isOnBike = false;
			isDriving = false;
			isPassenger = false;
			if (isNumPad8Pressed && !isPassenger && !isDriving && !isAiming && currentMovementMode == MovementMode.Rotating && !isJumping)
			{
				MovePedForward();
			}
			if (isNumPad2Pressed && !isPassenger && !isDriving && !isAiming && currentMovementMode == MovementMode.Rotating && !isJumping)
			{
				MovePedBackward();
			}
		}
		UpdatePedHeading();
		UpdateSplitScreenSharedMem();
		if (isPedCameraActive && p2CamHandle != 0 && (Entity)(object)spawnedPed != (Entity)null && !((Entity)spawnedPed).IsDead)
		{
			UpdatePedCamera();
			if (aimCrosshairEnabled && (Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists() && isPedCameraActive && currentAimMode == AimMode.FreeAim && isControllerConnected && controllerState != null && controllerState.Buttons[4] && !IsMeleeWeapon((WeaponHash)Function.Call<int>((Hash)751455270629331523L, spawnedPed)) && !spawnedPed.IsInVehicle() && activeCamInEngine == 2)
			{
				Vector3 freeAimTarget = GetFreeAimTarget();
				DrawFreeAimCrosshair(freeAimTarget);
			}
		}
	}

	private void InitSplitScreenMemory()
	{
		try
		{
			sharedMemory = MemoryMappedFile.CreateOrOpen("GTASplitScreenCoop", 12L);
			accessor = sharedMemory.CreateViewAccessor();
		}
		catch (Exception ex)
		{
			UI.Notify("Memory Bridge Failed: " + ex.Message);
		}
	}

	private void UpdateSplitScreenSharedMem()
	{
		bool flag = Function.Call<bool>(unchecked(unchecked((Hash)(-5763681587332382773L))));
		bool flag2 = activeCamHandle != 0 && Function.Call<bool>(unchecked(unchecked((Hash)(-6365501523852348146L))), activeCamHandle);
		bool camActive = (activeSecondaryIndex == -1)
			? (isPedCameraActive && ((Entity)(object)spawnedPed != (Entity)null))
			: IsExtraPedAlive(activeSecondaryIndex);
		if (!camActive || !flag2 || flag)
		{
			if (accessor != null)
			{
				accessor.Write(0L, 0);
			}
			return;
		}
		int frameCount = Game.FrameCount;
		int total = (numPlayers >= 2 && numPlayers <= 4) ? numPlayers : 2;
		int num = (frameCount % total) + 1; // 1=P1 (game cam), 2=P2, 3=P3, 4=P4
		// Escreve o selector ANTES de pedir o render, para o .asi nunca
		// associar um frame a camera errada (janela de corrida).
		if (accessor != null)
		{
			accessor.Write(0L, 1);
			accessor.Write(4L, num);
			accessor.Write(8L, frameCount);
		}
		if (num == 1)
		{
			Function.Call((Hash)569060033405794044L, false, false, 0, true, false);
		}
		else
		{
			int cam = (num == 2) ? p2CamHandle : extraCamHandles[num - 3];
			if (cam == 0 || !Function.Call<bool>(unchecked(unchecked((Hash)(-6365501523852348146L))), cam))
			{
				cam = p2CamHandle;
				num = 2;
			}
			if (cam != 0)
			{
				// desativa todas as cameras secundarias antes de ativar a atual
				if (p2CamHandle != 0) Function.Call(unchecked(unchecked((Hash)175562857184911236L)), p2CamHandle, false);
				for (int ci = 0; ci < MAX_EXTRA; ci++)
					if (extraCamHandles[ci] != 0) Function.Call(unchecked(unchecked((Hash)175562857184911236L)), extraCamHandles[ci], false);
				Function.Call(unchecked(unchecked((Hash)175562857184911236L)), cam, true);
				activeCamHandle = cam;
			}
			Function.Call((Hash)569060033405794044L, true, false, 0, true, false);
		}
		activeCamInEngine = num;
	}

	private void ShutdownSplitScreenMemory()
	{
		if (accessor != null)
		{
			accessor.Dispose();
			accessor = null;
		}
		if (sharedMemory != null)
		{
			sharedMemory.Dispose();
			sharedMemory = null;
		}
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(IntPtr hObject);

	private void CheckControllerConnection()
	{
		int gameTime = Game.GameTime;
		if (isControllerConnected || selectedControllerProductGuid == Guid.Empty || gameTime - lastControllerReconnectCheck < 5000)
		{
			return;
		}
		lastControllerReconnectCheck = gameTime;
		try
		{
			using DirectInput directInput = new DirectInput();
			IList<DeviceInstance> devices = directInput.GetDevices(DeviceType.Gamepad, DeviceEnumerationFlags.AllDevices);
			IList<DeviceInstance> devices2 = directInput.GetDevices(DeviceType.Joystick, DeviceEnumerationFlags.AllDevices);
			List<DeviceInstance> list = new List<DeviceInstance>();
			list.AddRange(devices);
			list.AddRange(devices2);
			DeviceInstance deviceInstance = list.Find((DeviceInstance d) => d.ProductGuid == selectedControllerProductGuid);
			if (deviceInstance != null)
			{
				selectedControllerIndex = list.IndexOf(deviceInstance);
				ConnectToSelectedController();
				if (isControllerConnected)
				{
					UI.Notify("Controller automatically reconnected!");
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private void UpdateControllerState()
	{
		if (!isControllerConnected || controller == null)
		{
			return;
		}
		try
		{
			if (controllerState != null)
			{
				previousControllerState = controllerState;
			}
			float value = leftStickY;
			float value2 = leftStickX;
			controller.Poll();
			controllerState = controller.GetCurrentState();
			float num = ApplyDeadzone(controllerState.X, 0.4f);
			float num2 = ApplyDeadzone(controllerState.Y, 0.4f);
			float num3 = ApplyDeadzone(controllerState.RotationX, 0.4f);
			float num4 = ApplyDeadzone(controllerState.RotationY, 0.4f);
			leftStickX = num / 32767.5f - 1f;
			leftStickY = num2 / 32767.5f - 1f;
			rightStickX = num3 / 32767.5f - 1f;
			rightStickY = num4 / 32767.5f - 1f;
			float rawZ = controllerState.Z;
			ParseTriggersFromZAxis(rawZ);
			leftStickY = 0f - leftStickY;
			rightStickY = 0f - rightStickY;
			leftStickX = ApplyDeadzoneConverted(leftStickX, 0.4f);
			leftStickY = ApplyDeadzoneConverted(leftStickY, 0.4f);
			rightStickX = ApplyDeadzoneConverted(rightStickX, 0.4f);
			rightStickY = ApplyDeadzoneConverted(rightStickY, 0.4f);
			leftStickX = ApplyStickFilter(leftStickX, leftStickFilterX, 0.3f);
			leftStickY = ApplyStickFilter(leftStickY, leftStickFilterY, 0.3f);
			rightStickX = ApplyStickFilter(rightStickX, rightStickFilterX, 0.3f);
			rightStickY = ApplyStickFilter(rightStickY, rightStickFilterY, 0.3f);
			leftStickFilterX = leftStickX;
			leftStickFilterY = leftStickY;
			rightStickFilterX = rightStickX;
			rightStickFilterY = rightStickY;
			if ((Entity)(object)spawnedPed != (Entity)null && !spawnedPed.IsInVehicle() && !isAiming && !isShooting)
			{
				bool flag = Math.Abs(value) > 0.1f || Math.Abs(value2) > 0.1f;
				bool flag2 = Math.Abs(leftStickY) > 0.1f || Math.Abs(leftStickX) > 0.1f;
				if (flag && !flag2)
				{
					spawnedPed.Task.ClearAll();
					spawnedPed.Task.StandStill(1);
				}
			}
		}
		catch (Exception)
		{
			isControllerConnected = false;
			UI.Notify("Controller Disconnected");
		}
	}

	private void ParseTriggersFromZAxis(float rawZ)
	{
		if (rawZ < 32767.5f)
		{
			leftTrigger = 1f - rawZ / 32767.5f;
			rightTrigger = 0f;
		}
		else
		{
			leftTrigger = 0f;
			rightTrigger = (rawZ - 32767.5f) / 32767.5f;
		}
		leftTrigger = ApplyTriggerDeadzone(leftTrigger);
		rightTrigger = ApplyTriggerDeadzone(rightTrigger);
	}

	private float ApplyTriggerDeadzone(float value)
	{
		if (value < 0.05f)
		{
			return 0f;
		}
		return (value - 0.05f) / 0.95f;
	}

	private float ApplyDeadzone(float value, float deadzone)
	{
		float num = 32767.5f;
		if (Math.Abs(value - num) < deadzone * num)
		{
			return num;
		}
		return value;
	}

	private float ApplyDeadzoneConverted(float value, float deadzone)
	{
		if (Math.Abs(value) < deadzone)
		{
			return 0f;
		}
		float num = (Math.Abs(value) - deadzone) / (1f - deadzone);
		float num2 = (float)Math.Pow(num, 1.5);
		return (float)Math.Sign(value) * num2;
	}

	private float ApplyStickFilter(float current, float previous, float smoothing)
	{
		return previous + (current - previous) * smoothing;
	}

	private bool IsMeleeWeapon(WeaponHash w)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Invalid comparison between Unknown and I4
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Invalid comparison between Unknown and I4
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Invalid comparison between Unknown and I4
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Invalid comparison between Unknown and I4
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Invalid comparison between Unknown and I4
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Invalid comparison between Unknown and I4
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Invalid comparison between Unknown and I4
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Invalid comparison between Unknown and I4
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Invalid comparison between Unknown and I4
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Invalid comparison between Unknown and I4
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Invalid comparison between Unknown and I4
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Invalid comparison between Unknown and I4
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Invalid comparison between Unknown and I4
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Invalid comparison between Unknown and I4
		if ((int)w != -1569615261 && (int)w != -1716189206 && (int)w != 1737195953 && (int)w != 1317494643 && (int)w != -1786099057 && (int)w != -2067956739 && (int)w != 1141786504 && (int)w != -102323637 && (int)w != -1834847097 && (int)w != -102973651 && (int)w != -581044007 && (int)w != -538741184 && (int)w != -1810795771)
		{
			return (int)w == 419712736;
		}
		return true;
	}

	private void HandleControllerInput()
	{
		//IL_0257: Unknown result type (might be due to invalid IL or missing references)
		//IL_025a: Unknown result type (might be due to invalid IL or missing references)
		//IL_015b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0160: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_03df: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_032a: Unknown result type (might be due to invalid IL or missing references)
		//IL_032f: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ca: Unknown result type (might be due to invalid IL or missing references)
		if (!isControllerConnected || controllerState == null)
		{
			return;
		}
		try
		{
			if (controllerState.Buttons[7] && !previousControllerState.Buttons[7])
			{
				SpawnPed();
			}
		}
		catch (Exception ex)
		{
			UI.ShowSubtitle("Controller error: " + ex.Message);
		}
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		try
		{
			if (controllerState.Buttons[9] && !previousControllerState.Buttons[9])
			{
				TogglePedCamera();
			}
			if (controllerState.Buttons[0] && !previousControllerState.Buttons[0])
			{
				ToggleRunning();
			}
			bool flag = controllerState.Buttons[1];
			bool flag2 = previousControllerState.Buttons[1];
			isWeaponBtnHeld = flag;
			if (flag && !flag2)
			{
				weaponBtnPressTime = DateTime.UtcNow;
			}
			if (!flag && flag2)
			{
				double totalSeconds = (DateTime.UtcNow - weaponBtnPressTime).TotalSeconds;
				if (totalSeconds < 0.3)
				{
					ToggleHolster();
				}
			}
			if (controllerState.Buttons[2] && !previousControllerState.Buttons[2])
			{
				if (spawnedPed.IsInVehicle())
				{
					Vehicle currentVehicle = spawnedPed.CurrentVehicle;
					if ((Entity)(object)currentVehicle != (Entity)null)
					{
						Model model = ((Entity)currentVehicle).Model;
						if (!model.IsBike)
						{
							Function.Call((Hash)8838316509574349803L, spawnedPed, currentVehicle);
						}
					}
				}
				else if ((Entity)(object)spawnedPed != (Entity)null && !Function.Call<bool>(unchecked(unchecked((Hash)(-4970237673611311218L))), spawnedPed))
				{
					Function.Call(unchecked(unchecked((Hash)(-5275535984294217708L))), spawnedPed, true);
					pendingClimbCheck = true;
					climbCheckStartTime = Game.GameTime;
				}
			}
			if (controllerState.Buttons[3] && !previousControllerState.Buttons[3])
			{
				EnterOrExitVehicle();
			}
			bool flag3 = controllerState.Buttons[4];
			bool flag4 = controllerState.Buttons[5] && !previousControllerState.Buttons[5];
			WeaponHash w = (WeaponHash)Function.Call<int>((Hash)751455270629331523L, spawnedPed);
			bool flag5 = IsMeleeWeapon(w);
			bool flag6 = !flag5;
			int num = controllerState.PointOfViewControllers[0];
			int num2 = previousControllerState.PointOfViewControllers[0];
			if (spawnedPed.IsInVehicle() && flag6)
			{
				if (flag3)
				{
					Vector3 val;
					if (currentAimMode == AimMode.FreeAim)
					{
						float lastFrameTime = Game.LastFrameTime;
						if (Math.Abs(rightStickX) > 0.05f)
						{
							freeAimYaw -= rightStickX * 140f * lastFrameTime;
						}
						if (Math.Abs(rightStickY) > 0.05f)
						{
							freeAimPitch = Math.Max(-40f, Math.Min(30f, freeAimPitch + rightStickY * 80f * lastFrameTime));
						}
						val = GetFreeAimTarget();
					}
					else
					{
						if (nearbyTargets.Count == 0)
						{
							UpdateNearbyTargets();
						}
						val = ((nearbyTargets.Count <= 0 || currentTargetIndex >= nearbyTargets.Count || !((Entity)(object)nearbyTargets[currentTargetIndex] != (Entity)null) || !((Entity)nearbyTargets[currentTargetIndex]).Exists()) ? (((Entity)spawnedPed).Position + ((Entity)spawnedPed).ForwardVector * 50f) : (((Entity)nearbyTargets[currentTargetIndex]).Position + new Vector3(0f, 0f, 0.5f)));
					}
					if (flag4)
					{
						Function.Call((Hash)5877331030622116717L, spawnedPed, val.X, val.Y, val.Z, 3337513804u);
					}
					if (currentAimMode == AimMode.LockOn)
					{
						if (num == 9000 && num2 != 9000)
						{
							SwitchAimingTarget();
						}
						if (num == 27000 && num2 != 27000)
						{
							SwitchAimingTarget(next: false);
						}
					}
				}
				else
				{
					if (!flag4)
					{
						Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), spawnedPed);
					}
					nearbyTargets.Clear();
				}
				return;
			}
			if (currentAimMode == AimMode.FreeAim)
			{
				if (flag3 && !spawnedPed.IsInVehicle() && flag6)
				{
					if (!wasLBHeldFreeAim)
					{
						freeAimYaw = camYaw;
						freeAimPitch = camPitch;
						wasLBHeldFreeAim = true;
					}
					freeAimRBHeld = controllerState.Buttons[5];
				}
				else
				{
					if (isFreeAiming)
					{
						Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), spawnedPed);
						isFreeAiming = false;
						freeAimRBHeld = false;
					}
					wasLBHeldFreeAim = false;
					if (flag4 && flag5)
					{
						AttackNearestPed();
					}
				}
			}
			else
			{
				if (flag4)
				{
					if (isAiming && !flag5)
					{
						ShootWhileAiming();
					}
					else
					{
						AttackNearestPed();
					}
				}
				if (flag3 && !isAiming && !flag5)
				{
					StartAiming();
				}
				else if (!flag3 && isAiming)
				{
					StopAiming();
				}
			}
			if (controllerState.Buttons[8] && !previousControllerState.Buttons[8] && !spawnedPed.IsInVehicle())
			{
				ToggleCrouch();
			}
			if (controllerState.Buttons[6] && !previousControllerState.Buttons[6] && !spawnedPed.IsInVehicle())
			{
				ToggleRagdoll();
			}
			if (num == 0 && num2 != 0)
			{
				EmoteAndSpeak();
			}
			if (num == 18000 && num2 != 18000)
			{
				TeleportToPlayerOne();
			}
			if (num == 27000 && num2 != 27000)
			{
				if (isWeaponBtnHeld)
				{
					CycleWeapon(next: false);
				}
				else
				{
					isFirstPerson = !isFirstPerson;
					UI.Notify(isFirstPerson ? "First Person" : "Third Person");
				}
			}
			if (num == 9000 && num2 != 9000 && isWeaponBtnHeld)
			{
				CycleWeapon(next: true);
			}
		}
		catch (Exception)
		{
			UI.ShowSubtitle("Player 2 Does Not Exist");
		}
	}

	private void OnKeyDown(object sender, KeyEventArgs e)
	{
		HandleExtraKeyDown(e.KeyCode);
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_049b: Unknown result type (might be due to invalid IL or missing references)
		//IL_04af: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b9: Unknown result type (might be due to invalid IL or missing references)
		if (e.KeyCode == Keys.T && (Entity)(object)spawnedPed != (Entity)null)
		{
			CheckPlayerEnterAsPassenger();
			if (((Entity)spawnedPed).IsDead && Vector3.Distance(((Entity)Game.Player.Character).Position, ((Entity)spawnedPed).Position) < 2f)
			{
				Game.Player.Character.Task.PlayAnimation("amb@medic@standing@tendtodead@base", "base", 3f, -8f, -1, (AnimationFlags)1, 0f);
				Script.Wait(1500);
				Function.Call(unchecked(unchecked((Hash)(-7494211186245853174L))), Game.Player.Character, "amb@medic@standing@tendtodead@base", "base", 1f);
				Function.Call((Hash)8195582117541601333L, spawnedPed);
				Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), spawnedPed);
				Function.Call(unchecked(unchecked((Hash)(-5865380420870110134L))), spawnedPed, 15, 10, 0);
				((Entity)spawnedPed).Health = ((Entity)spawnedPed).MaxHealth;
			}
		}
		if (e.KeyCode == Keys.L && (Entity)(object)spawnedPed != (Entity)null)
		{
			double totalSeconds = (DateTime.UtcNow - lastKeyPressTime).TotalSeconds;
			if (totalSeconds < 0.5)
			{
				isTopDownView = true;
				isFirstPerson = false;
				UI.Notify("Top View");
			}
			else if (isTopDownView)
			{
				isTopDownView = false;
				UI.Notify("Third Person");
			}
			else
			{
				isFirstPerson = !isFirstPerson;
				UI.Notify(isFirstPerson ? "First Person" : "Third Person");
			}
			lastKeyPressTime = DateTime.UtcNow;
		}
		if (e.KeyCode == Keys.Prior)
		{
			ToggleMenu();
		}
		switch (e.KeyCode)
		{
		case Keys.N:
			SpawnPed();
			break;
		case Keys.Multiply:
			TogglePlayerAsEnemy();
			break;
		case Keys.NumPad8:
			isNumPad8Pressed = true;
			break;
		case Keys.NumPad2:
			isNumPad2Pressed = true;
			break;
		case Keys.NumPad4:
			if (isWeaponBtnHeld)
			{
				CycleWeapon(next: false);
			}
			else if (isAiming)
			{
				SwitchAimingTarget(next: false);
			}
			else
			{
				isNumPad4Pressed = true;
			}
			break;
		case Keys.NumPad6:
			if (isWeaponBtnHeld)
			{
				CycleWeapon(next: true);
			}
			else if (isAiming)
			{
				SwitchAimingTarget();
			}
			else
			{
				isNumPad6Pressed = true;
			}
			break;
		case Keys.NumPad1:
			if (!isAiming)
			{
				AttackNearestPed();
				break;
			}
			ShootWhileAiming();
			isShooting = true;
			break;
		case Keys.NumPad7:
			isNumPad7Pressed = true;
			isWeaponBtnHeld = true;
			weaponBtnPressTime = DateTime.UtcNow;
			break;
		case Keys.NumPad3:
			isNumPad3Pressed = true;
			if (!IsPedEnteringVehicle())
			{
				EnterOrExitVehicle();
			}
			if ((Entity)(object)spawnedPed != (Entity)null && !spawnedPed.IsInVehicle() && spawnedPed.IsRagdoll)
			{
				ToggleAttachment();
			}
			break;
		case Keys.NumPad5:
			isNumPad5Pressed = true;
			ToggleRunning();
			break;
		case Keys.NumPad9:
			isNumPad9Pressed = true;
			if (!((Entity)(object)spawnedPed != (Entity)null))
			{
				break;
			}
			if (spawnedPed.IsInVehicle())
			{
				Vehicle currentVehicle = spawnedPed.CurrentVehicle;
				if ((Entity)(object)currentVehicle != (Entity)null)
				{
					Model model = ((Entity)currentVehicle).Model;
					if (!model.IsBike)
					{
						Function.Call((Hash)8838316509574349803L, spawnedPed, currentVehicle);
					}
				}
			}
			else if (!Function.Call<bool>(unchecked(unchecked((Hash)(-4970237673611311218L))), spawnedPed))
			{
				Function.Call(unchecked(unchecked((Hash)(-5275535984294217708L))), spawnedPed, true);
				pendingClimbCheck = true;
				climbCheckStartTime = Game.GameTime;
			}
			break;
		case Keys.Subtract:
			TeleportToPlayerOne();
			break;
		case Keys.Add:
			EmoteAndSpeak();
			break;
		case Keys.Divide:
			isNumPadDividePressed = true;
			ToggleRagdoll();
			break;
		case Keys.Next:
			ChangePedModel();
			break;
		case Keys.K:
			TogglePedCamera();
			break;
		case Keys.Decimal:
			isDecimalPressed = true;
			if (spawnedPed.IsInVehicle())
			{
				UpdateNearbyTargets();
				if (nearbyTargets.Count > 0)
				{
					Vector3 val = ((Entity)nearbyTargets[0]).Position + new Vector3(0f, 0f, 0.5f);
					Function.Call((Hash)4934852959810141199L, spawnedPed, val.X, val.Y, val.Z);
				}
			}
			else if (!isAiming)
			{
				StartAiming();
			}
			break;
		case Keys.NumPad0:
			ToggleCrouch();
			break;
		}
	}

	private void OnKeyUp(object sender, KeyEventArgs e)
	{
		HandleExtraKeyUp(e.KeyCode);
		switch (e.KeyCode)
		{
		case Keys.NumPad8:
			isNumPad8Pressed = false;
			if ((Entity)(object)spawnedPed != (Entity)null && isDriving)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, spawnedPed.CurrentVehicle, 27, 1);
			}
			else if ((Entity)(object)spawnedPed != (Entity)null && !spawnedPed.IsInVehicle())
			{
				spawnedPed.Task.ClearAll();
				spawnedPed.Task.StandStill(1);
			}
			break;
		case Keys.NumPad2:
			isNumPad2Pressed = false;
			if ((Entity)(object)spawnedPed != (Entity)null && isDriving)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, spawnedPed.CurrentVehicle, 27, 1);
			}
			else if ((Entity)(object)spawnedPed != (Entity)null && !spawnedPed.IsInVehicle())
			{
				spawnedPed.Task.ClearAll();
				spawnedPed.Task.StandStill(1);
			}
			break;
		case Keys.NumPad3:
			isNumPad3Pressed = false;
			break;
		case Keys.NumPad4:
			isNumPad4Pressed = false;
			if ((Entity)(object)spawnedPed != (Entity)null && isDriving)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, spawnedPed.CurrentVehicle, 27, 1);
			}
			break;
		case Keys.NumPad6:
			isNumPad6Pressed = false;
			if ((Entity)(object)spawnedPed != (Entity)null && isDriving)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, spawnedPed.CurrentVehicle, 27, 1);
			}
			break;
		case Keys.NumPad1:
			if (isAiming && isShooting)
			{
				isShooting = false;
			}
			break;
		case Keys.NumPad7:
		{
			isNumPad7Pressed = false;
			isWeaponBtnHeld = false;
			double totalSeconds = (DateTime.UtcNow - weaponBtnPressTime).TotalSeconds;
			if (totalSeconds < 0.3)
			{
				ToggleHolster();
			}
			break;
		}
		case Keys.NumPad5:
			isNumPad5Pressed = false;
			break;
		case Keys.NumPad9:
			isNumPad9Pressed = false;
			break;
		case Keys.Divide:
			isNumPadDividePressed = false;
			break;
		case Keys.Decimal:
			isDecimalPressed = false;
			StopAiming();
			break;
		case Keys.Multiply:
		case Keys.Add:
		case Keys.Separator:
		case Keys.Subtract:
			break;
		}
	}

	private void TeleportToPlayerOne()
	{
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Invalid comparison between Unknown and I4
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0132: Unknown result type (might be due to invalid IL or missing references)
		//IL_0137: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			return;
		}
		if (spawnedPed.IsRagdoll)
		{
			Function.Call(unchecked(unchecked((Hash)(-5681229974298341846L))), spawnedPed, false);
			Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), spawnedPed);
			Function.Call(unchecked(unchecked((Hash)(-5681229974298341846L))), spawnedPed, true);
		}
		Ped character = Game.Player.Character;
		if (!character.IsInVehicle())
		{
			((Entity)spawnedPed).Position = ((Entity)character).Position;
			return;
		}
		Vehicle currentVehicle = character.CurrentVehicle;
		bool flag = (Entity)(object)currentVehicle.Driver == (Entity)(object)character;
		VehicleSeat val = FindFreeSeat(currentVehicle, !flag);
		if ((int)val != -3)
		{
			Ped pedOnSeat = currentVehicle.GetPedOnSeat(val);
			if ((Entity)(object)pedOnSeat != (Entity)null && ((Entity)pedOnSeat).Exists() && ((Entity)pedOnSeat).IsDead)
			{
				Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), pedOnSeat);
			}
			spawnedPed.Task.WarpIntoVehicle(currentVehicle, val);
		}
		else
		{
			((Entity)spawnedPed).Position = ((Entity)character).Position + new Vector3(2f, 2f, 0f);
		}
	}

	private void MovePedForward()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		MovePedToLocation(((Entity)spawnedPed).ForwardVector * MoveSpeed);
	}

	private void MovePedBackward()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		MovePedToLocation(-((Entity)spawnedPed).ForwardVector * MoveSpeed);
	}

	private void MovePedToLocation(Vector3 direction)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed != (Entity)null)
		{
			Vector3 position = ((Entity)spawnedPed).Position;
			Vector3 val = position + direction;
			Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), spawnedPed, val.X, val.Y, val.Z, 15f, 20f, 0);
		}
	}

	private void UpdatePedHeading()
	{
		//IL_1014: Unknown result type (might be due to invalid IL or missing references)
		//IL_1019: Unknown result type (might be due to invalid IL or missing references)
		//IL_101b: Unknown result type (might be due to invalid IL or missing references)
		//IL_101d: Unknown result type (might be due to invalid IL or missing references)
		//IL_1022: Unknown result type (might be due to invalid IL or missing references)
		//IL_1027: Unknown result type (might be due to invalid IL or missing references)
		//IL_07e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_07f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0802: Unknown result type (might be due to invalid IL or missing references)
		//IL_0807: Unknown result type (might be due to invalid IL or missing references)
		//IL_080c: Unknown result type (might be due to invalid IL or missing references)
		//IL_1066: Unknown result type (might be due to invalid IL or missing references)
		//IL_106b: Unknown result type (might be due to invalid IL or missing references)
		//IL_1073: Unknown result type (might be due to invalid IL or missing references)
		//IL_1078: Unknown result type (might be due to invalid IL or missing references)
		//IL_107d: Unknown result type (might be due to invalid IL or missing references)
		//IL_08c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_08d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_08e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_08e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_08eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_1133: Unknown result type (might be due to invalid IL or missing references)
		//IL_1138: Unknown result type (might be due to invalid IL or missing references)
		//IL_1140: Unknown result type (might be due to invalid IL or missing references)
		//IL_1145: Unknown result type (might be due to invalid IL or missing references)
		//IL_114a: Unknown result type (might be due to invalid IL or missing references)
		//IL_09a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_09b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_09c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_09c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_09ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_1200: Unknown result type (might be due to invalid IL or missing references)
		//IL_1205: Unknown result type (might be due to invalid IL or missing references)
		//IL_1207: Unknown result type (might be due to invalid IL or missing references)
		//IL_120c: Unknown result type (might be due to invalid IL or missing references)
		//IL_120e: Unknown result type (might be due to invalid IL or missing references)
		//IL_1213: Unknown result type (might be due to invalid IL or missing references)
		//IL_121e: Unknown result type (might be due to invalid IL or missing references)
		//IL_1223: Unknown result type (might be due to invalid IL or missing references)
		//IL_1228: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a80: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a94: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a9f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0aa4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0aa9: Unknown result type (might be due to invalid IL or missing references)
		//IL_12de: Unknown result type (might be due to invalid IL or missing references)
		//IL_12e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_12e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_12ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_12ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_12f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_12fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_1301: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b5f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b73: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b7e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b83: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b88: Unknown result type (might be due to invalid IL or missing references)
		//IL_13b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_13bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_13be: Unknown result type (might be due to invalid IL or missing references)
		//IL_13c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_13ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_13d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c3e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c52: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c5d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c62: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c67: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ee6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ef1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ef6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0efe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0f03: Unknown result type (might be due to invalid IL or missing references)
		//IL_0f05: Unknown result type (might be due to invalid IL or missing references)
		//IL_0f0a: Unknown result type (might be due to invalid IL or missing references)
		//IL_1489: Unknown result type (might be due to invalid IL or missing references)
		//IL_148e: Unknown result type (might be due to invalid IL or missing references)
		//IL_1496: Unknown result type (might be due to invalid IL or missing references)
		//IL_149b: Unknown result type (might be due to invalid IL or missing references)
		//IL_14a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_16fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_1701: Unknown result type (might be due to invalid IL or missing references)
		//IL_1703: Unknown result type (might be due to invalid IL or missing references)
		//IL_1705: Unknown result type (might be due to invalid IL or missing references)
		//IL_170a: Unknown result type (might be due to invalid IL or missing references)
		//IL_170f: Unknown result type (might be due to invalid IL or missing references)
		//IL_171f: Unknown result type (might be due to invalid IL or missing references)
		//IL_1727: Unknown result type (might be due to invalid IL or missing references)
		//IL_172c: Unknown result type (might be due to invalid IL or missing references)
		//IL_1735: Unknown result type (might be due to invalid IL or missing references)
		//IL_173a: Unknown result type (might be due to invalid IL or missing references)
		//IL_1745: Unknown result type (might be due to invalid IL or missing references)
		//IL_174a: Unknown result type (might be due to invalid IL or missing references)
		//IL_1752: Unknown result type (might be due to invalid IL or missing references)
		//IL_1757: Unknown result type (might be due to invalid IL or missing references)
		//IL_1759: Unknown result type (might be due to invalid IL or missing references)
		//IL_175e: Unknown result type (might be due to invalid IL or missing references)
		//IL_049c: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0d1d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0d31: Unknown result type (might be due to invalid IL or missing references)
		//IL_0d3c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0d41: Unknown result type (might be due to invalid IL or missing references)
		//IL_0d46: Unknown result type (might be due to invalid IL or missing references)
		//IL_1556: Unknown result type (might be due to invalid IL or missing references)
		//IL_155b: Unknown result type (might be due to invalid IL or missing references)
		//IL_155d: Unknown result type (might be due to invalid IL or missing references)
		//IL_155f: Unknown result type (might be due to invalid IL or missing references)
		//IL_1564: Unknown result type (might be due to invalid IL or missing references)
		//IL_156f: Unknown result type (might be due to invalid IL or missing references)
		//IL_1574: Unknown result type (might be due to invalid IL or missing references)
		//IL_1579: Unknown result type (might be due to invalid IL or missing references)
		//IL_0518: Unknown result type (might be due to invalid IL or missing references)
		//IL_0dfc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0e10: Unknown result type (might be due to invalid IL or missing references)
		//IL_0e1b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0e20: Unknown result type (might be due to invalid IL or missing references)
		//IL_0e25: Unknown result type (might be due to invalid IL or missing references)
		//IL_162f: Unknown result type (might be due to invalid IL or missing references)
		//IL_1634: Unknown result type (might be due to invalid IL or missing references)
		//IL_1636: Unknown result type (might be due to invalid IL or missing references)
		//IL_1638: Unknown result type (might be due to invalid IL or missing references)
		//IL_1643: Unknown result type (might be due to invalid IL or missing references)
		//IL_1648: Unknown result type (might be due to invalid IL or missing references)
		//IL_164d: Unknown result type (might be due to invalid IL or missing references)
		//IL_03a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_03bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_03cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_05f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0602: Unknown result type (might be due to invalid IL or missing references)
		//IL_0607: Unknown result type (might be due to invalid IL or missing references)
		//IL_060c: Unknown result type (might be due to invalid IL or missing references)
		if (!((Entity)(object)spawnedPed != (Entity)null) || spawnedPed.IsInVehicle())
		{
			return;
		}
		if (isJumping)
		{
			bool flag = Game.GameTime - jumpStartTime > 600;
			bool flag2 = !((Entity)spawnedPed).IsInAir && Game.GameTime - jumpStartTime > 200;
			if (flag || flag2)
			{
				isJumping = false;
			}
		}
		float lastFrameTime = Game.LastFrameTime;
		float num = 260f;
		if (isAiming)
		{
			num *= 0.5f;
		}
		float num2 = num * lastFrameTime;
		bool flag3 = Math.Abs(leftStickFilterY) > 0.1f;
		bool flag4 = Math.Abs(leftStickY) > 0.1f;
		bool flag5 = flag3 && !flag4;
		switch (currentMovementMode)
		{
		case MovementMode.Rotating:
		{
			bool flag6 = isAiming || (currentAimMode == AimMode.FreeAim && isControllerConnected && controllerState != null && controllerState.Buttons[4] && !IsMeleeWeapon((WeaponHash)Function.Call<int>((Hash)751455270629331523L, spawnedPed)));
			if (!flag6)
			{
				if (rightStickX < -0.1f)
				{
					camYaw += 120f * Math.Abs(rightStickX) * lastFrameTime;
				}
				else if (rightStickX > 0.1f)
				{
					camYaw -= 120f * Math.Abs(rightStickX) * lastFrameTime;
				}
				if (rightStickY > 0.1f)
				{
					camPitch = Math.Min(camPitch + 80f * rightStickY * lastFrameTime, 25f);
				}
				else if (rightStickY < -0.1f)
				{
					camPitch = Math.Max(camPitch + 80f * rightStickY * lastFrameTime, -60f);
				}
			}
			if (!flag6 && !isJumping)
			{
				if (isNumPad4Pressed)
				{
					Ped val12 = spawnedPed;
					((Entity)val12).Heading = ((Entity)val12).Heading + num2;
					camYaw = ((Entity)spawnedPed).Heading;
					camPitch = -10f;
				}
				else if (isNumPad6Pressed)
				{
					Ped val13 = spawnedPed;
					((Entity)val13).Heading = ((Entity)val13).Heading - num2;
					camYaw = ((Entity)spawnedPed).Heading;
					camPitch = -10f;
				}
			}
			if (isJumping)
			{
				break;
			}
			bool flag7 = Math.Abs(leftStickX) > 0.1f || Math.Abs(leftStickY) > 0.1f;
			if (flag6 && flag7)
			{
				aimMoveActive = true;
				float num5 = (isPedCameraActive ? camYaw : GameplayCamera.Rotation.Z);
				float num6 = num5 * (float)Math.PI / 180f;
				float num7 = 0f - (float)Math.Sin(num6);
				float num8 = (float)Math.Cos(num6);
				float num9 = (float)Math.Cos(num6);
				float num10 = (float)Math.Sin(num6);
				float num11 = num7 * leftStickY + num9 * leftStickX;
				float num12 = num8 * leftStickY + num10 * leftStickX;
				float val14 = (float)Math.Sqrt(leftStickX * leftStickX + leftStickY * leftStickY);
				val14 = Math.Min(val14, 1f);
				float num13 = (isRunning ? 3f : (0.1f + 0.9f * val14));
				Vector3 val15 = ((Entity)spawnedPed).Position + new Vector3(num11, num12, 0f) * 20f;
				Vector3 freeAimTarget = GetFreeAimTarget();
				Function.Call((Hash)1238871098294766272L, ((Entity)spawnedPed).Handle, val15.X, val15.Y, val15.Z, freeAimTarget.X, freeAimTarget.Y, freeAimTarget.Z, num13, freeAimRBHeld, 0.1f, 1.5f, false, 0, false, 3337513804u);
			}
			else if (flag6 && !flag7)
			{
				aimMoveActive = false;
				if (!freeAimRBHeld)
				{
					Vector3 freeAimTarget2 = GetFreeAimTarget();
					Function.Call((Hash)7381949471095111073L, ((Entity)spawnedPed).Handle, freeAimTarget2.X, freeAimTarget2.Y, freeAimTarget2.Z, -1, false, false);
				}
			}
			else if (!flag6 && flag7)
			{
				aimMoveActive = false;
				float num14 = (isPedCameraActive ? camYaw : GameplayCamera.Rotation.Z);
				float num15 = num14 * (float)Math.PI / 180f;
				float num16 = 0f - (float)Math.Sin(num15);
				float num17 = (float)Math.Cos(num15);
				float num18 = (float)Math.Cos(num15);
				float num19 = (float)Math.Sin(num15);
				float num20 = num16 * leftStickY + num18 * leftStickX;
				float num21 = num17 * leftStickY + num19 * leftStickX;
				float val16 = (float)Math.Sqrt(leftStickX * leftStickX + leftStickY * leftStickY);
				val16 = Math.Min(val16, 1f);
				float num22 = (isRunning ? 3f : (0.1f + 0.9f * val16));
				Vector3 val17 = ((Entity)spawnedPed).Position + new Vector3(num20, num21, 0f) * 20f;
				float num23 = (float)Math.Atan2(0f - num20, num21) * (180f / (float)Math.PI);
				float num24;
				for (num24 = num23 - ((Entity)spawnedPed).Heading; num24 > 180f; num24 -= 360f)
				{
				}
				for (; num24 < -180f; num24 += 360f)
				{
				}
				Ped val18 = spawnedPed;
				((Entity)val18).Heading = ((Entity)val18).Heading + num24 * Math.Min(num2 / 90f, 1f);
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val17.X, val17.Y, val17.Z, num22, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (!flag6)
			{
				aimMoveActive = false;
				if (isNumPad8Pressed && !isJumping)
				{
					camYaw = ((Entity)spawnedPed).Heading;
					camPitch = -10f;
					MovePedForward();
				}
				else if (isNumPad2Pressed && !isJumping)
				{
					camYaw = ((Entity)spawnedPed).Heading;
					camPitch = -10f;
					MovePedBackward();
				}
				else if (flag5 && !isNumPad8Pressed && !isNumPad2Pressed)
				{
					spawnedPed.Task.ClearAll();
					spawnedPed.Task.StandStill(1);
				}
			}
			break;
		}
		case MovementMode.Alternative:
			if (isNumPad8Pressed && !isNumPad2Pressed && !isNumPad6Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val19 = ((Entity)spawnedPed).Position + new Vector3(-1f, 0f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val19.X, val19.Y, val19.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad2Pressed && !isNumPad8Pressed && !isNumPad6Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val20 = ((Entity)spawnedPed).Position + new Vector3(1f, 0f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val20.X, val20.Y, val20.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad2Pressed && isNumPad4Pressed && !isNumPad8Pressed && !isNumPad6Pressed && !isJumping)
			{
				Vector3 val21 = ((Entity)spawnedPed).Position + new Vector3(1f, -1f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val21.X, val21.Y, val21.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad2Pressed && isNumPad6Pressed && !isNumPad8Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val22 = ((Entity)spawnedPed).Position + new Vector3(1f, 1f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val22.X, val22.Y, val22.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad4Pressed && !isNumPad8Pressed && !isNumPad6Pressed && !isNumPad2Pressed && !isJumping)
			{
				Vector3 val23 = ((Entity)spawnedPed).Position + new Vector3(0f, -1f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val23.X, val23.Y, val23.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad6Pressed && !isNumPad8Pressed && !isNumPad4Pressed && !isNumPad2Pressed && !isJumping)
			{
				Vector3 val24 = ((Entity)spawnedPed).Position + new Vector3(0f, 1f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val24.X, val24.Y, val24.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad8Pressed && isNumPad4Pressed && !isNumPad2Pressed && !isNumPad6Pressed && !isJumping)
			{
				Vector3 val25 = ((Entity)spawnedPed).Position + new Vector3(-1f, -1f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val25.X, val25.Y, val25.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad8Pressed && isNumPad6Pressed && !isNumPad2Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val26 = ((Entity)spawnedPed).Position + new Vector3(-1f, 1f, 0f) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val26.X, val26.Y, val26.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			if ((Math.Abs(leftStickX) > 0.1f || Math.Abs(leftStickY) > 0.1f) && !isJumping)
			{
				Vector3 val27 = new Vector3(0f - leftStickX, leftStickY, 0f) * MoveSpeed;
				Vector3 val28 = ((Entity)spawnedPed).Position + val27;
				float num25 = (float)Math.Sqrt(leftStickX * leftStickX + leftStickY * leftStickY);
				float num26 = 15f * num25;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val28.X, val28.Y, val28.Z, num26, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (flag5 && !isNumPad8Pressed && !isNumPad2Pressed && !isNumPad4Pressed && !isNumPad6Pressed && !isAiming && !isShooting)
			{
				spawnedPed.Task.ClearAll();
				spawnedPed.Task.StandStill(1);
			}
			break;
		case MovementMode.SA:
		{
			Vector3 direction = GameplayCamera.Direction;
			Vector3 val = Vector3.Cross(direction, Vector3.WorldUp);
			if (isNumPad8Pressed && !isNumPad2Pressed && !isNumPad6Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val2 = ((Entity)spawnedPed).Position + direction * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val2.X, val2.Y, val2.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad2Pressed && !isNumPad8Pressed && !isNumPad6Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val3 = ((Entity)spawnedPed).Position - direction * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val3.X, val3.Y, val3.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad2Pressed && isNumPad4Pressed && !isNumPad8Pressed && !isNumPad6Pressed && !isJumping)
			{
				Vector3 val4 = ((Entity)spawnedPed).Position + (-direction + -val) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val4.X, val4.Y, val4.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad2Pressed && isNumPad6Pressed && !isNumPad8Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val5 = ((Entity)spawnedPed).Position + (-direction + val) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val5.X, val5.Y, val5.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad4Pressed && !isNumPad8Pressed && !isNumPad6Pressed && !isNumPad2Pressed && !isJumping)
			{
				Vector3 val6 = ((Entity)spawnedPed).Position + -val * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val6.X, val6.Y, val6.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad6Pressed && !isNumPad8Pressed && !isNumPad4Pressed && !isNumPad2Pressed && !isJumping)
			{
				Vector3 val7 = ((Entity)spawnedPed).Position + val * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val7.X, val7.Y, val7.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad8Pressed && isNumPad4Pressed && !isNumPad2Pressed && !isNumPad6Pressed && !isJumping)
			{
				Vector3 val8 = ((Entity)spawnedPed).Position + (direction + -val) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val8.X, val8.Y, val8.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			else if (isNumPad8Pressed && isNumPad6Pressed && !isNumPad2Pressed && !isNumPad4Pressed && !isJumping)
			{
				Vector3 val9 = ((Entity)spawnedPed).Position + (direction + val) * MoveSpeed;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val9.X, val9.Y, val9.Z, MoveSpeed, -1, ((Entity)spawnedPed).Heading, 0f);
			}
			if ((Math.Abs(leftStickX) > 0.1f || Math.Abs(leftStickY) > 0.1f) && !isJumping)
			{
				direction = GameplayCamera.Direction;
				val = Vector3.Cross(direction, Vector3.WorldUp);
				direction.Normalize();
				val.Normalize();
				Vector3 val10 = (direction * leftStickY + val * (0f - leftStickX)) * MoveSpeed;
				Vector3 val11 = ((Entity)spawnedPed).Position + val10;
				float num3 = (float)Math.Sqrt(leftStickX * leftStickX + leftStickY * leftStickY);
				float num4 = 15f * num3;
				Function.Call(unchecked(unchecked((Hash)(-2924147101113880693L))), ((Entity)spawnedPed).Handle, val11.X, val11.Y, val11.Z, num4, -1, ((Entity)spawnedPed).Heading, 0f);
				if (num3 > 0.3f)
				{
					float heading = (float)Math.Atan2(0f - leftStickX, leftStickY) * (180f / (float)Math.PI);
					((Entity)spawnedPed).Heading = heading;
				}
			}
			else if (flag5 && !isNumPad8Pressed && !isNumPad2Pressed && !isNumPad4Pressed && !isNumPad6Pressed && !isAiming && !isShooting)
			{
				spawnedPed.Task.ClearAll();
				spawnedPed.Task.StandStill(1);
			}
			break;
		}
		}
	}

	private void EnterOrExitVehicle()
	{
		if ((Entity)(object)spawnedPed != (Entity)null)
		{
			if (spawnedPed.IsInVehicle())
			{
				LeaveVehicle();
			}
			else
			{
				EnterVehicle();
			}
		}
	}

	private void DrivePed()
	{
		//IL_0982: Unknown result type (might be due to invalid IL or missing references)
		//IL_098d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0998: Unknown result type (might be due to invalid IL or missing references)
		//IL_09a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_09ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_09d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_09e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_09f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0891: Unknown result type (might be due to invalid IL or missing references)
		//IL_089f: Unknown result type (might be due to invalid IL or missing references)
		//IL_08aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_08b4: Unknown result type (might be due to invalid IL or missing references)
		Vehicle currentVehicle = spawnedPed.CurrentVehicle;
		if ((Entity)(object)currentVehicle == (Entity)null || !isDriving)
		{
			return;
		}
		if (!Function.Call<bool>(unchecked(unchecked((Hash)(-5894675489681108178L))), currentVehicle))
		{
			Function.Call((Hash)2636792098548582430L, currentVehicle, true, false, false);
		}
		bool flag = isNumPad8Pressed || leftTrigger > 0.1f;
		bool flag2 = isNumPad2Pressed || rightTrigger > 0.1f;
		bool flag3 = (controllerState != null && controllerState.Buttons[0]) || isNumPad5Pressed;
		bool flag4 = leftStickX < -0.1f;
		bool flag5 = leftStickX > 0.1f;
		if ((steerLeft && !flag4) || (steerRight && !flag5))
		{
			Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 27, 1);
		}
		steerLeft = isNumPad4Pressed || flag4;
		steerRight = isNumPad6Pressed || flag5;
		if ((flag && flag2) || flag3)
		{
			Function.Call(unchecked(unchecked((Hash)(-322125827305283333L))), currentVehicle, true);
			wasControllerAccelerating = true;
		}
		else
		{
			Function.Call(unchecked(unchecked((Hash)(-322125827305283333L))), currentVehicle, false);
		}
		if (flag3 && !flag)
		{
			if (steerRight && !steerLeft)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 5, 1);
			}
			else if (steerLeft && !steerRight)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 4, 1);
			}
			else
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 24, 1);
			}
			wasControllerAccelerating = true;
			return;
		}
		if (Function.Call<bool>((Hash)6917332199840217984L, spawnedPed) && (Entity)(object)currentVehicle.Driver == (Entity)(object)spawnedPed)
		{
			if (!planeAvoidanceSet)
			{
				Function.Call(unchecked(unchecked((Hash)(-8455200377489400507L))), currentVehicle, false);
				planeAvoidanceSet = true;
			}
			bool flag6 = leftStickY > 0.2f;
			bool isInAir = ((Entity)currentVehicle).IsInAir;
			if (flag || flag2 || steerLeft || steerRight || flag6)
			{
				planePhysicsSpeed = Math.Min(planePhysicsSpeed + 0.4f, 60f);
				Vector3 position = ((Entity)currentVehicle).Position;
				float num = (float)((double)((Entity)currentVehicle).Heading * Math.PI / 180.0);
				float num2 = (flag ? 1f : (flag2 ? (-1f) : 0f)) * 500f;
				float num3 = 0f;
				if (Math.Abs(leftStickX) > 0.15f)
				{
					num3 = leftStickX * 300f;
				}
				else if (steerLeft)
				{
					num3 = -300f;
				}
				else if (steerRight)
				{
					num3 = 300f;
				}
				float num4 = position.X + (float)Math.Sin(num) * num2 + (float)Math.Cos(num) * num3;
				float num5 = position.Y + (float)Math.Cos(num) * num2 - (float)Math.Sin(num) * num3;
				if (isInAir)
				{
					if (flag && flag6)
					{
						Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 15, 1);
					}
					else if (flag)
					{
						Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 16, 1);
					}
					else
					{
						Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 27, 1);
					}
					float num6 = (0f - leftStickY) * 400f;
					float num7 = position.Z + num6;
					Function.Call((Hash)2553607858489408392L, spawnedPed, currentVehicle, 0, 0, num4, num5, num7, 4, 60f, 1f, -1f, 0f, -500f, true);
				}
				else
				{
					bool flag7 = flag || steerLeft || steerRight || flag2;
					if (flag7 && !wasTaxiing)
					{
						Function.Call((Hash)2553607858489408392L, spawnedPed, currentVehicle, 0, 0, num4, num5, position.Z, 4, 60f, 1f, -1f, 0f, -500f, true);
					}
					else if (!flag7 && wasTaxiing)
					{
						planePhysicsSpeed = 0f;
						Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 27, 1);
					}
					wasTaxiing = flag7;
				}
			}
			else
			{
				planePhysicsSpeed = 0f;
				Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), spawnedPed);
				Function.Call(unchecked(unchecked((Hash)(-6101071032835299883L))), currentVehicle, 0f);
			}
			return;
		}
		planeAvoidanceSet = false;
		wasTaxiing = false;
		planePhysicsSpeed = 0f;
		if (currentDrivingMode == DrivingMode.Classic)
		{
			if (flag && !flag2)
			{
				if (steerRight)
				{
					Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 8, 1);
				}
				else if (steerLeft)
				{
					Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 7, 1);
				}
				else
				{
					Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 32, 1);
				}
			}
			else if (flag2 && !flag)
			{
				if (steerRight)
				{
					Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 14, 1);
				}
				else if (steerLeft)
				{
					Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 13, 1);
				}
				else
				{
					Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 22, 1);
				}
			}
			else if (steerRight && !steerLeft)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 5, 1);
			}
			else if (steerLeft && !steerRight)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 4, 1);
			}
			if (isOnBike && (Entity)(object)currentVehicle.Driver == (Entity)(object)spawnedPed)
			{
				bool flag8 = currentVehicle.Speed > 5f;
				float num8 = 0f - leftStickY;
				bool flag9 = num8 > 0.2f;
				if (flag8 && flag9)
				{
					float num9 = num8 * 0.55f;
					((Entity)currentVehicle).Rotation = new Vector3(((Entity)currentVehicle).Rotation.X + num9, ((Entity)currentVehicle).Rotation.Y, ((Entity)currentVehicle).Rotation.Z);
					Function.Call((Hash)8143371989984347952L, currentVehicle);
				}
			}
		}
		else
		{
			if (!steerLeft && !steerRight)
			{
				Function.Call((Hash)4803349002010823870L, currentVehicle, 0f);
			}
			if (flag)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 9, 1);
			}
			else if (flag2)
			{
				Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 22, 1);
			}
			if (steerLeft)
			{
				float num10 = 1.3f * Math.Abs(leftStickX);
				((Entity)currentVehicle).Rotation = new Vector3(((Entity)currentVehicle).Rotation.X, ((Entity)currentVehicle).Rotation.Y, ((Entity)currentVehicle).Rotation.Z + num10);
			}
			else if (steerRight)
			{
				float num11 = -1.3f * Math.Abs(leftStickX);
				((Entity)currentVehicle).Rotation = new Vector3(((Entity)currentVehicle).Rotation.X, ((Entity)currentVehicle).Rotation.Y, ((Entity)currentVehicle).Rotation.Z + num11);
			}
		}
		bool flag10 = flag || flag2 || steerLeft || steerRight || flag3;
		if (wasControllerAccelerating && !flag10)
		{
			Function.Call(unchecked(unchecked((Hash)(-4311672250463297239L))), spawnedPed, currentVehicle, 27, 1);
		}
		wasControllerAccelerating = flag10;
	}

	private void StartDrivingTransition()
	{
		lastTransitionTime = DateTime.Now;
	}

	private void CheckPlayerEnterAsPassenger()
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		if (PlayerTwoExists && spawnedPed.IsInVehicle())
		{
			Vehicle currentVehicle = spawnedPed.CurrentVehicle;
			Vector3 position = ((Entity)Game.Player.Character).Position;
			if (position.DistanceTo(((Entity)currentVehicle).Position) < 3.5f)
			{
				Game.Player.Character.Task.EnterVehicle(currentVehicle, (VehicleSeat)0);
				Function.Call((Hash)7964673893782916215L, Game.Player.Character, true);
			}
		}
		if (Game.Player.Character.IsInVehicle())
		{
			Vehicle currentVehicle2 = Game.Player.Character.CurrentVehicle;
			Function.Call((Hash)8838316509574349803L, Game.Player.Character, currentVehicle2);
			Function.Call((Hash)7964673893782916215L, Game.Player.Character, true);
		}
	}

	private bool TryLoadModel(uint modelHash, int timeoutMs)
	{
		if (!Function.Call<bool>(unchecked(unchecked((Hash)(-4600028794834362734L))), modelHash))
		{
			return false;
		}
		Function.Call(unchecked(unchecked((Hash)(-7620891402436058964L))), modelHash);
		int gameTime = Game.GameTime;
		while (!Function.Call<bool>(unchecked(unchecked((Hash)(-7447569096790455982L))), modelHash))
		{
			if (Game.GameTime - gameTime > timeoutMs)
			{
				return false;
			}
			Script.Yield();
		}
		return true;
	}

	private void SpawnPed()
	{
		//IL_00a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_010b: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Invalid comparison between Unknown and I4
		//IL_029c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		//IL_021c: Unknown result type (might be due to invalid IL or missing references)
		//IL_021e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0222: Invalid comparison between Unknown and I4
		//IL_01ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_0231: Unknown result type (might be due to invalid IL or missing references)
		//IL_0942: Unknown result type (might be due to invalid IL or missing references)
		if (!PlayerTwoExists)
		{
			string text = lastSelectedModel.Trim();
			if (string.IsNullOrEmpty(text))
			{
				text = "PLAYER_ZERO";
			}
			int num = Function.Call<int>(unchecked(unchecked((Hash)(-3292914402564945716L))), text);
			if (!TryLoadModel((uint)num, 8000))
			{
				UI.Notify("Model not found: " + text + ". Using Michael.");
				num = 225514697;
				if (!TryLoadModel((uint)num, 8000))
				{
					UI.Notify("Ped streaming isn't ready yet â€” try spawning again in a moment.");
					return;
				}
				lastSelectedModel = "Player_Zero";
				SaveSettings();
			}
			for (int i = 0; i < 3; i++)
			{
				Script.Yield();
			}
			spawnedPed = World.CreatePed(num, ((Entity)Game.Player.Character).Position);
			if (((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists()) && TryLoadModel((uint)num, 4000))
			{
				for (int j = 0; j < 3; j++)
				{
					Script.Yield();
				}
				spawnedPed = World.CreatePed(num, ((Entity)Game.Player.Character).Position);
			}
			if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
			{
				UI.Notify("Failed to create ped with hash: " + num + ". Try again.");
				Function.Call(unchecked(unchecked((Hash)(-1931210984146806101L))), (uint)num);
				return;
			}
			spawnedPed.BlockPermanentEvents = false;
			PlayerTwoExists = true;
			SpawnExtraPlayers();
			Ped character = Game.Player.Character;
			if (character.IsInVehicle())
			{
				Vehicle currentVehicle = character.CurrentVehicle;
				if ((Entity)(object)currentVehicle.Driver == (Entity)(object)character)
				{
					VehicleSeat val = FindFreeSeat(currentVehicle, includeDriver: false);
					if ((int)val != -3)
					{
						spawnedPed.Task.WarpIntoVehicle(currentVehicle, val);
					}
				}
				else if (Function.Call<bool>((Hash)2498470473267324521L, currentVehicle, -1, true))
				{
					spawnedPed.Task.WarpIntoVehicle(currentVehicle, (VehicleSeat)(-1));
				}
				else
				{
					VehicleSeat val2 = FindFreeSeat(currentVehicle, includeDriver: false);
					if ((int)val2 != -3)
					{
						spawnedPed.Task.WarpIntoVehicle(currentVehicle, val2);
					}
				}
			}
			else
			{
				Function.Call(unchecked(unchecked((Hash)(-7954516656429786791L))), spawnedPed);
			}
			if (p2CamHandle == 0)
			{
				p2CamHandle = Function.Call<int>(unchecked(unchecked((Hash)(-4352696267611446977L))), "DEFAULT_SCRIPTED_CAMERA", true);
				Function.Call((Hash)5566862829459727406L, p2CamHandle, ((Entity)spawnedPed).Position.X, ((Entity)spawnedPed).Position.Y, ((Entity)spawnedPed).Position.Z);
				Function.Call(unchecked(unchecked((Hash)(-5675638381820719033L))), p2CamHandle, 60f);
				Function.Call(unchecked(unchecked((Hash)(-4069970946825105022L))), p2CamHandle, 0.225f);
				Function.Call(unchecked(unchecked((Hash)(-8350298819953304435L))), p2CamHandle, false);
			}
			isPedCameraActive = false;
			pedBlip = ((Entity)spawnedPed).AddBlip();
			pedBlip.Sprite = (BlipSprite)1;
			pedBlip.Color = (BlipColor)3;
			pedBlip.Name = "Player 2";
			UI.Notify("Player 2 Spawned");
			if (autoApplyBummyOnSpawn) ApplyBummyToAllPlayers();
			camYaw = ((Entity)spawnedPed).Heading;
			camPitch = -10f;
			ShowPedStats();
			spawnedPed.BlockPermanentEvents = true;
			Function.Call((Hash)1616366714517706933L, spawnedPed, 400);
			Function.Call((Hash)7743618636000454307L, spawnedPed, 400);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 3, false);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 33, false);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 48, true);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 107, true);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 146, false);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 117, false);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 157, true);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 208, true);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 226, true);
			Function.Call((Hash)1807067481085428835L, spawnedPed, 229, true);
			Function.Call(unchecked(unchecked((Hash)(-5948256542791926255L))), spawnedPed, true, true);
			Function.Call(unchecked(unchecked((Hash)(-1452570157180153684L))), spawnedPed, false);
			Function.Call((Hash)7011436265342456540L, spawnedPed, 1000f);
			Function.Call((Hash)2767847656522943876L, spawnedPed, 1, true);
			string value = settings.GetValue("Player2Money", "Money");
			Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, int.TryParse(value, out var result) ? result : 0);
			Function.Call((Hash)6604407477447426083L, spawnedPed, false);
			Function.Call((Hash)7173112365129895767L, spawnedPed, false);
			Function.Call((Hash)7756369285497873698L, spawnedPed, 50000);
			Function.Call((Hash)4884243307403809085L, spawnedPed, 500000);
			Function.Call((Hash)4350590797670664571L, spawnedPed, 2);
			Function.Call((Hash)5592521861259579479L, spawnedPed, 0);
			Function.Call((Hash)8858501697828937398L, spawnedPed, 100);
			Function.Call(unchecked(unchecked((Hash)(-1421300284113336712L))), spawnedPed, true);
			Function.Call((Hash)8116279360099375049L, spawnedPed, 0, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 60, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 58, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 27, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 26, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 8, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 5, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 46, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 27, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 17, false);
			if (pedStatsItem.Index == 1)
			{
				showPedStats = true;
			}
			LoadOutfit();
			ownedWeapons.Clear();
			Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, 2725352035u, true);
			ownedWeapons.Add((WeaponHash)453432689);
			weaponCycleIndex = 0;
			currentEquippedWeapon = (WeaponHash)453432689;
		}
		else
		{
			PlayerTwoExists = false;
			RemoveExtraPlayers();
			((Entity)spawnedPed).Delete();
			UI.Notify("Player 2 Deleted");
			spawnedPed = null;
			if (p2CamHandle != 0)
			{
				Function.Call((Hash)175562857184911236L, p2CamHandle, false);
				Function.Call(unchecked(unchecked((Hash)(-8765965544174378263L))), p2CamHandle, false);
				p2CamHandle = 0;
			}
			Function.Call((Hash)569060033405794044L, false, false, 0, true, false);
			isPedCameraActive = false;
			if (isAttached)
			{
				DetachFromVehicle();
			}
		}
	}

	private VehicleSeat FindFreeSeat(Vehicle v, bool includeDriver)
	{
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		if (!((Entity)(object)v == (Entity)null) && ((Entity)v).Exists())
		{
			if (includeDriver)
			{
				int num = VehicleSeatToNativeIndex((VehicleSeat)(-1));
				bool flag = Function.Call<bool>((Hash)2498470473267324521L, v, num, true);
				if (!flag)
				{
					Ped pedOnSeat = v.GetPedOnSeat((VehicleSeat)(-1));
					if ((Entity)(object)pedOnSeat != (Entity)null && ((Entity)pedOnSeat).Exists() && ((Entity)pedOnSeat).IsDead)
					{
						flag = true;
					}
				}
				if (flag)
				{
					return (VehicleSeat)(-1);
				}
			}
			for (int i = 0; i <= 7; i++)
			{
				VehicleSeat val = (VehicleSeat)i;
				int num2 = VehicleSeatToNativeIndex(val);
				bool flag2 = Function.Call<bool>((Hash)2498470473267324521L, v, num2, true);
				if (!flag2)
				{
					Ped pedOnSeat2 = v.GetPedOnSeat(val);
					if ((Entity)(object)pedOnSeat2 != (Entity)null && ((Entity)pedOnSeat2).Exists() && ((Entity)pedOnSeat2).IsDead)
					{
						flag2 = true;
					}
				}
				if (flag2)
				{
					return val;
				}
			}
			return (VehicleSeat)(-3);
		}
		return (VehicleSeat)(-3);
	}

	private void UpdatePedBlip()
	{
		try
		{
			if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists()) return;
			if (pedBlip == null || !pedBlip.Exists())
			{
				pedBlip = ((Entity)spawnedPed).AddBlip();
			}
			pedBlip.Sprite = (BlipSprite)1; // seta
			pedBlip.Color = (BlipColor)3;   // azul (P2)
			pedBlip.Scale = 0.8f;
			pedBlip.Name = "Player 2";
		}
		catch { }
	}

	private void CycleWeapon(bool next)
	{
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0152: Unknown result type (might be due to invalid IL or missing references)
		//IL_015c: Expected I4, but got Unknown
		//IL_0173: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Expected I4, but got Unknown
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_018b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Invalid comparison between Unknown and I4
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		if (ownedWeapons.Count == 0)
		{
			foreach (WeaponHash value in Enum.GetValues(typeof(WeaponHash)))
			{
				if ((int)value != -1569615261 && spawnedPed.Weapons.HasWeapon(value))
				{
					ownedWeapons.Add(value);
				}
			}
			if (ownedWeapons.Count == 0)
			{
				UI.Notify("No weapons. Add via menu first.");
				return;
			}
			weaponCycleIndex = 0;
		}
		if (next)
		{
			weaponCycleIndex = (weaponCycleIndex + 1) % ownedWeapons.Count;
		}
		else
		{
			weaponCycleIndex = (weaponCycleIndex - 1 + ownedWeapons.Count) % ownedWeapons.Count;
		}
		currentEquippedWeapon = ownedWeapons[weaponCycleIndex];
		Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
		spawnedPed.Weapons.Give(currentEquippedWeapon, 250, true, true);
		Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, (uint)(int)currentEquippedWeapon, true);
		if (!spawnedPed.Weapons.HasWeapon(currentEquippedWeapon))
		{
			spawnedPed.Weapons.Give(currentEquippedWeapon, 250, true, true);
		}
		Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, (uint)(int)currentEquippedWeapon, true);
		UI.Notify("Weapon: " + ((object)currentEquippedWeapon).ToString());
	}

	private void ToggleHolster()
	{
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_0091: Invalid comparison between Unknown and I4
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ef: Expected I4, but got Unknown
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		if (!isWeaponHolstered)
		{
			Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
			isWeaponHolstered = true;
			return;
		}
		foreach (WeaponHash ownedWeapon in ownedWeapons)
		{
			spawnedPed.Weapons.Give(ownedWeapon, 250, false, false);
		}
		if ((int)currentEquippedWeapon != -1569615261)
		{
			Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
			spawnedPed.Weapons.Give(currentEquippedWeapon, 250, true, true);
			Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, (uint)(int)currentEquippedWeapon, true);
		}
		isWeaponHolstered = false;
	}

	private void EnterVehicle()
	{
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cc: Invalid comparison between Unknown and I4
		//IL_00db: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null || spawnedPed.IsInVehicle())
		{
			return;
		}
		Vehicle nearestCar = GetNearestCar();
		if ((Entity)(object)nearestCar == (Entity)null)
		{
			return;
		}
		if (spawnedPed.IsRagdoll)
		{
			Function.Call(unchecked(unchecked((Hash)(-5681229974298341846L))), spawnedPed, false);
			Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), spawnedPed);
			Function.Call(unchecked(unchecked((Hash)(-5681229974298341846L))), spawnedPed, true);
		}
		VehicleSeat val = (VehicleSeat)(-3);
		bool flag = (Entity)(object)nearestCar.Driver == (Entity)(object)Game.Player.Character;
		if (flag && !isPlayerEnemy)
		{
			val = FindFreeSeat(nearestCar, includeDriver: false);
		}
		else
		{
			val = ((!flag) ? ((VehicleSeat)(-1)) : ((VehicleSeat)(-1)));
		}
		if ((int)val == -3)
		{
			UI.Notify("Vehicle is full!");
			return;
		}
		Ped pedOnSeat = nearestCar.GetPedOnSeat(val);
		if ((Entity)(object)pedOnSeat != (Entity)null && ((Entity)pedOnSeat).Exists() && ((Entity)pedOnSeat).IsDead)
		{
			Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), pedOnSeat);
		}
		int num = VehicleSeatToNativeIndex(val);
		float num2 = (isRunning ? 2f : 1f);
		int num3 = 8;
		int num4 = 10000;
		Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), spawnedPed, true);
		InputArgument[] array = new InputArgument[7]
		{
			((Entity)spawnedPed).Handle,
			((Entity)nearestCar).Handle,
			num4,
			num,
			num2,
			num3,
			0
		};
		Function.Call(unchecked(unchecked((Hash)(-4463541488414843736L))), array);
	}

	private int VehicleSeatToNativeIndex(VehicleSeat seat)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Expected I4, but got Unknown
		return ((int)seat - -1) switch
		{
			0 => -1, 
			1 => 0, 
			2 => 1, 
			3 => 2, 
			_ => -1, 
		};
	}

	private bool IsPedEnteringVehicle()
	{
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return false;
		}
		return Function.Call<bool>(unchecked(unchecked((Hash)(-4970237673611311218L))), spawnedPed);
	}

	private void LeaveVehicle()
	{
		if (!((Entity)(object)spawnedPed != (Entity)null) || !spawnedPed.IsInVehicle())
		{
			return;
		}
		Vehicle currentVehicle = spawnedPed.CurrentVehicle;
		if ((Entity)(object)currentVehicle != (Entity)null)
		{
			Function.Call((Hash)4803349002010823870L, currentVehicle, 0f);
			Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), spawnedPed);
			Script.Wait(0);
			if (currentVehicle.Speed < 7f)
			{
				Function.Call(unchecked(unchecked((Hash)(-3180721793039024638L))), spawnedPed, currentVehicle, 0);
			}
			else
			{
				Function.Call(unchecked(unchecked((Hash)(-3180721793039024638L))), spawnedPed, currentVehicle, 4160);
			}
		}
	}

	private void EmoteAndSpeak()
	{
		if ((Entity)(object)spawnedPed != (Entity)null)
		{
			Ped nearestPed = GetNearestPed();
			if ((Entity)(object)nearestPed != (Entity)null)
			{
				Function.Call(unchecked(unchecked((Hash)(-8213159594590722974L))), ((Entity)spawnedPed).Handle, "GENERIC_INSULT_HIGH", "SPEECH_PARAMS_FORCE_SHOUTED_CLEAR", 1);
				EmotionalReaction(nearestPed);
			}
		}
	}

	private void EmotionalReaction(Ped ped)
	{
		if ((Entity)(object)ped != (Entity)null)
		{
			Function.Call(unchecked(unchecked((Hash)(-8213159594590722974L))), ((Entity)ped).Handle, "GENERIC_ANGRY", "SPEECH_PARAMS_FORCE", 1);
		}
	}

	private Vehicle GetNearestCar()
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		Vehicle result = null;
		float num = float.MaxValue;
		Vehicle[] allVehicles = World.GetAllVehicles();
		foreach (Vehicle val in allVehicles)
		{
			float num2 = Vector3.Distance(((Entity)spawnedPed).Position, ((Entity)val).Position);
			if (num2 < num)
			{
				result = val;
				num = num2;
			}
		}
		return result;
	}

	private void AttackNearestPed()
	{
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		UpdateNearbyTargets();
		if (nearbyTargets.Count == 0 || currentTargetIndex >= nearbyTargets.Count)
		{
			return;
		}
		Ped val = nearbyTargets[currentTargetIndex];
		if ((Entity)(object)val == (Entity)null || !((Entity)val).Exists())
		{
			return;
		}
		if (!Function.Call<bool>(unchecked(unchecked((Hash)(-5080053655205152867L))), spawnedPed))
		{
			Function.Call(unchecked(unchecked((Hash)(-1051902207227935612L))), spawnedPed, val, 0, 0);
			return;
		}
		WeaponHash w = (WeaponHash)Function.Call<int>((Hash)751455270629331523L, spawnedPed);
		if (IsMeleeWeapon(w))
		{
			Function.Call((Hash)2048242048576781881L, spawnedPed, val, 0f, -1f, 0f, 0);
		}
		else
		{
			Function.Call((Hash)637987121588266866L, spawnedPed, val, 5000, 3337513804u);
		}
	}

	private Ped GetNearestPed()
	{
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		Ped result = null;
		float num = float.MaxValue;
		Ped[] allPeds = World.GetAllPeds();
		foreach (Ped val in allPeds)
		{
			if ((Entity)(object)val != (Entity)(object)Game.Player.Character && (Entity)(object)val != (Entity)(object)spawnedPed && ((Entity)val).IsAlive)
			{
				float num2 = Vector3.Distance(((Entity)val).Position, ((Entity)spawnedPed).Position);
				if (num2 < num)
				{
					num = num2;
					result = val;
				}
			}
		}
		return result;
	}

	private Ped GetNearestNPC()
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		return World.GetClosestPed(((Entity)spawnedPed).Position, 5f);
	}

	private Vehicle GetNearestVehicle()
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		return World.GetClosestVehicle(((Entity)spawnedPed).Position, 10f);
	}

	private void StartAiming()
	{
		if (!((Entity)(object)spawnedPed != (Entity)null) || isAiming)
		{
			return;
		}
		UpdateNearbyTargets();
		if (nearbyTargets.Count > 0)
		{
			currentTargetIndex = 0;
			AimAtCurrentTarget();
			isAiming = true;
			if (LaserAim)
			{
				DrawLaserSight(spawnedPed, nearbyTargets[currentTargetIndex]);
			}
		}
	}

	private void UpdateNearbyTargets()
	{
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		nearbyTargets.Clear();
		Ped[] allPeds = World.GetAllPeds();
		foreach (Ped val in allPeds)
		{
			if (!((Entity)(object)val == (Entity)null) && ((Entity)val).Exists() && !((Entity)(object)val == (Entity)(object)spawnedPed) && ((Entity)val).IsAlive && !((Entity)val).IsDead && (isPlayerEnemy || !((Entity)(object)val == (Entity)(object)Game.Player.Character)))
			{
				float num = Vector3.Distance(((Entity)spawnedPed).Position, ((Entity)val).Position);
				if (num <= 50f)
				{
					nearbyTargets.Add(val);
				}
			}
		}
		SortTargetsByDistance();
	}

	private void SortTargetsByDistance()
	{
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		if (nearbyTargets.Count <= 1)
		{
			return;
		}
		for (int i = 0; i < nearbyTargets.Count - 1; i++)
		{
			for (int j = i + 1; j < nearbyTargets.Count; j++)
			{
				float num = Vector3.Distance(((Entity)spawnedPed).Position, ((Entity)nearbyTargets[i]).Position);
				float num2 = Vector3.Distance(((Entity)spawnedPed).Position, ((Entity)nearbyTargets[j]).Position);
				if (num > num2)
				{
					Ped value = nearbyTargets[i];
					nearbyTargets[i] = nearbyTargets[j];
					nearbyTargets[j] = value;
				}
			}
		}
	}

	private void AimAtCurrentTarget()
	{
		if ((Entity)(object)spawnedPed != (Entity)null && nearbyTargets.Count > 0 && currentTargetIndex >= 0 && currentTargetIndex < nearbyTargets.Count)
		{
			if ((Entity)(object)nearbyTargets[currentTargetIndex] != (Entity)null && ((Entity)nearbyTargets[currentTargetIndex]).Exists() && ((Entity)nearbyTargets[currentTargetIndex]).IsAlive)
			{
				Function.Call(unchecked(unchecked((Hash)(-7254248491340026029L))), spawnedPed, nearbyTargets[currentTargetIndex], -1, false);
				Function.Call((Hash)5592521861259579479L, spawnedPed, 1);
			}
			else
			{
				SwitchAimingTarget();
			}
		}
	}

	private void SwitchAimingTarget(bool next = true)
	{
		if ((Entity)(object)spawnedPed == (Entity)null || !isAiming || nearbyTargets.Count <= 1 || isTargetSwitching)
		{
			return;
		}
		isTargetSwitching = true;
		UpdateNearbyTargets();
		if (nearbyTargets.Count > 0)
		{
			if (next)
			{
				currentTargetIndex++;
				if (currentTargetIndex >= nearbyTargets.Count)
				{
					currentTargetIndex = 0;
				}
			}
			else
			{
				currentTargetIndex--;
				if (currentTargetIndex < 0)
				{
					currentTargetIndex = nearbyTargets.Count - 1;
				}
			}
			AimAtCurrentTarget();
		}
		else
		{
			StopAiming();
		}
		isTargetSwitching = false;
	}

	private void UpdateFreeAim()
	{
		//IL_00fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_036f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0374: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists() || spawnedPed.IsInVehicle())
		{
			return;
		}
		float lastFrameTime = Game.LastFrameTime;
		if (Math.Abs(rightStickX) > 0.05f)
		{
			freeAimYaw -= rightStickX * 140f * lastFrameTime;
		}
		if (Math.Abs(rightStickY) > 0.05f)
		{
			freeAimPitch = Math.Max(-40f, Math.Min(30f, freeAimPitch + rightStickY * 80f * lastFrameTime));
		}
		freeAimYaw = (freeAimYaw % 360f + 360f) % 360f;
		if (isPedCameraActive && p2CamHandle != 0)
		{
			camYaw = freeAimYaw;
			camPitch = freeAimPitch;
		}
		if (aimMoveActive)
		{
			((Entity)spawnedPed).Heading = freeAimYaw;
			return;
		}
		Vector3 freeAimTarget = GetFreeAimTarget();
		((Entity)spawnedPed).Heading = freeAimYaw;
		bool flag = Function.Call<bool>((Hash)2643895309002103121L, spawnedPed);
		if (freeAimRBHeld)
		{
			if (flag)
			{
				freeAimShootTaskActive = false;
				isFreeAiming = true;
				freeAimWasRBHeld = freeAimRBHeld;
				return;
			}
			float num = Math.Abs(freeAimYaw - lastIssuedAimYaw);
			float num2 = Math.Abs(freeAimPitch - lastIssuedAimPitch);
			if (num > 180f)
			{
				num = 360f - num;
			}
			bool flag2 = freeAimRBHeld && !freeAimWasRBHeld;
			bool flag3 = num > 2f || num2 > 2f;
			if (flag2 || !freeAimShootTaskActive || flag3)
			{
				Function.Call((Hash)5592521861259579479L, spawnedPed, 0);
				Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), spawnedPed, true);
				Function.Call((Hash)5090980737222598918L, ((Entity)spawnedPed).Handle, freeAimTarget.X, freeAimTarget.Y, freeAimTarget.Z, 10000, 3337513804u);
				lastIssuedAimYaw = freeAimYaw;
				lastIssuedAimPitch = freeAimPitch;
				freeAimShootTaskActive = true;
			}
		}
		else
		{
			if (freeAimWasRBHeld)
			{
				Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), spawnedPed);
				freeAimShootTaskActive = false;
				lastIssuedAimYaw = 0f;
				lastIssuedAimPitch = 0f;
			}
			if (!flag)
			{
				Function.Call((Hash)7381949471095111073L, spawnedPed, freeAimTarget.X, freeAimTarget.Y, freeAimTarget.Z, -1, false, false);
			}
		}
		freeAimWasRBHeld = freeAimRBHeld;
		if (LaserAim)
		{
			Vector3 val = Function.Call<Vector3>((Hash)1711508347870014286L, spawnedPed, 57005, 0.1f, 0f, 0f);
			Function.Call((Hash)7742345298724472448L, val.X, val.Y, val.Z, freeAimTarget.X, freeAimTarget.Y, freeAimTarget.Z, 255, 0, 0, 200);
		}
		isFreeAiming = true;
	}

	private Vector3 GetFreeAimTarget()
	{
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		float num = freeAimYaw * (float)Math.PI / 180f;
		float num2 = freeAimPitch * (float)Math.PI / 180f;
		float num3 = (0f - (float)Math.Sin(num)) * (float)Math.Cos(num2);
		float num4 = (float)Math.Cos(num) * (float)Math.Cos(num2);
		float num5 = (float)Math.Sin(num2);
		Vector3 val = ((isPedCameraActive && p2CamHandle != 0) ? Function.Call<Vector3>(unchecked(unchecked((Hash)(-4989925752450652754L))), p2CamHandle) : (((Entity)spawnedPed).Position + new Vector3(0f, 0f, 0.65f)));
		return val + new Vector3(num3, num4, num5) * 120f;
	}

	private void DrawLaserSight(Ped shooter, Ped target)
	{
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		if (LaserAim && isAiming)
		{
			Vector3 val = Function.Call<Vector3>((Hash)1711508347870014286L, shooter, 57005, 0.1f, 0f, 0f);
			Vector3 val2 = ((Entity)target).Position + new Vector3(0f, 0f, 0.5f);
			Function.Call((Hash)7742345298724472448L, val.X, val.Y, val.Z, val2.X, val2.Y, val2.Z, 255, 0, 0, 255);
		}
	}

	private void ShootWhileAiming()
	{
		if (!((Entity)(object)spawnedPed == (Entity)null) && ((Entity)spawnedPed).Exists() && (currentAimMode != AimMode.FreeAim || !isFreeAiming) && isAiming && nearbyTargets.Count > 0 && currentTargetIndex >= 0 && currentTargetIndex < nearbyTargets.Count)
		{
			Ped val = nearbyTargets[currentTargetIndex];
			if ((Entity)(object)val != (Entity)null && ((Entity)val).Exists() && ((Entity)val).IsAlive)
			{
				Function.Call((Hash)5592521861259579479L, spawnedPed, 0);
				Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), spawnedPed, true);
				Function.Call((Hash)637987121588266866L, ((Entity)spawnedPed).Handle, val, 400, 3607063905u);
			}
			else
			{
				SwitchAimingTarget();
			}
		}
	}

	private void StopAiming()
	{
		if ((Entity)(object)spawnedPed != (Entity)null && isAiming)
		{
			Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), spawnedPed);
			isAiming = false;
			nearbyTargets.Clear();
			currentTargetIndex = 0;
			isTargetSwitching = false;
		}
	}

	private bool IsShopClerk(Ped ped)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		return ((Entity)ped).Model == new Model("mp_m_shopkeep_01");
	}

	private void TriggerRobbery(Ped clerk)
	{
		Function.Call(unchecked(unchecked((Hash)(-942744249984091888L))), clerk, -1, spawnedPed, -1, true);
		Function.Call(unchecked(unchecked((Hash)(-8213159594590722974L))), clerk, "GENERIC_SHOCKED_HIGH", "S_M_M_SHOPKEEP_01_WHITE_FULL_01", "SPEECH_PARAMS_FORCE_SHOUTED", 0);
		GiveMoneyToPed(clerk, spawnedPed);
	}

	private void GiveMoneyToPed(Ped clerk, Ped robber)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		Vector3 val = ((Entity)clerk).Position + ((Entity)clerk).ForwardVector * 0.5f;
		Prop val2 = World.CreateProp(new Model("prop_cash_pile_02"), val, true, true);
		((Entity)val2).AttachTo((Entity)(object)robber, robber.GetBoneIndex((Bone)57005), Vector3.Zero, Vector3.Zero);
	}

	private void ToggleRunning()
	{
		if (!isRunning && (Entity)(object)spawnedPed != (Entity)null)
		{
			MoveSpeed = 3f;
			isRunning = true;
		}
		else
		{
			isRunning = false;
			MoveSpeed = 0.5f;
		}
	}

	private void Jump()
	{
		if (!((Entity)(object)spawnedPed == (Entity)null) && !spawnedPed.IsInVehicle() && !spawnedPed.IsRagdoll && Game.GameTime - lastJumpTime >= 800)
		{
			Function.Call((Hash)784761447855974321L, spawnedPed);
			Function.Call(unchecked(unchecked((Hash)(-8513495709283970319L))), spawnedPed);
			isJumping = true;
			jumpStartTime = Game.GameTime;
			lastJumpTime = Game.GameTime;
		}
	}

	private void ToggleRagdoll()
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed != (Entity)null && !spawnedPed.IsInVehicle() && !spawnedPed.IsRagdoll)
		{
			Vector3 forwardVector = ((Entity)spawnedPed).ForwardVector;
			Function.Call(unchecked(unchecked((Hash)(-2925594997685655864L))), spawnedPed, 1500, 1500, 0, forwardVector.X, forwardVector.Y, forwardVector.Z, 1f, 0f, 0f, 0f, 0f, 0f, 0f);
		}
	}

	private void ToggleAttachment()
	{
		if (!((Entity)(object)spawnedPed == (Entity)null))
		{
			if (isAttached)
			{
				DetachFromVehicle();
			}
			else
			{
				AttachToNearestVehicle();
			}
		}
	}

	private void AttachToNearestVehicle()
	{
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed != (Entity)null && spawnedPed.IsRagdoll && !isAttached)
		{
			Vehicle closestVehicle = World.GetClosestVehicle(((Entity)spawnedPed).Position, 5f);
			if ((Entity)(object)closestVehicle != (Entity)null)
			{
				Vector3 boneCoord = spawnedPed.GetBoneCoord((Bone)36029);
				Vector3 position = ((Entity)closestVehicle).Position;
				Vector3 val = position + new Vector3(0f, 0f, 1f);
				Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), spawnedPed);
				Function.Call(unchecked(unchecked((Hash)(-5865380420870110134L))), spawnedPed, -1, -1, 0, false, false, false);
				ropeHandle = Function.Call<int>(unchecked(unchecked((Hash)(-1715071699791203808L))), new InputArgument[17]
				{
					boneCoord.X,
					boneCoord.Y,
					boneCoord.Z,
					0.0,
					0.0,
					0.0,
					2.0,
					4,
					2.0,
					2.0,
					1.0,
					false,
					false,
					true,
					1.0,
					false,
					0
				});
				Function.Call((Hash)4437713091426519747L, ropeHandle, spawnedPed, closestVehicle, boneCoord.X, boneCoord.Y, boneCoord.Z, val.X, val.Y, val.Z, 0, 0);
				isAttached = true;
			}
		}
	}

	private void DetachFromVehicle()
	{
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Expected Obj, but got Unknown
		if ((Entity)(object)spawnedPed != (Entity)null && isAttached && spawnedPed.IsRagdoll)
		{
			Function.Call(unchecked(unchecked((Hash)(-7630569688679760035L))), spawnedPed, true, true);
			if (ropeHandle != -1)
			{
				Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), spawnedPed);
			}
			int num = ropeHandle;
			Function.Call((Hash)5959531772662662729L, (InputArgument)new OutputArgument(num));
			ropeHandle = -1;
			isAttached = false;
		}
	}

	// --- Troca de personagens (menu PgUp) ---
	private int modelTargetPlayer = 2;   // jogador afetado pela troca de modelo (1,2,3)
	private int keyboardTargetPlayer = 3; // jogador controlado pelo teclado (1,2,3)

	private Ped GetCoopPed(int player)
	{
		try
		{
			if (player == 1) return Game.Player.Character;
			if (player == 2) return spawnedPed;
			if (player == 3 && extraPeds != null && extraPeds.Length > 0) return extraPeds[0];
			if (player == 4 && extraPeds != null && extraPeds.Length > 1) return extraPeds[1];
		}
		catch
		{
		}
		return null;
	}

	// Troca o modelo de um dos jogadores (1=P1, 2=P2, 3=P3).
	private bool ApplyCoopModel(int player, uint modelHash)
	{
		try
		{
			Function.Call(unchecked((Hash)(-7620891402436058964L)), modelHash); // REQUEST_MODEL
			int wait = 0;
			while (!Function.Call<bool>(unchecked((Hash)(-7447569096790455982L)), modelHash) && wait < 300)
			{
				Script.Yield();
				wait++;
			}
			if (!Function.Call<bool>(unchecked((Hash)(-7447569096790455982L)), modelHash))
				return false;

			if (player == 1)
			{
				Game.Player.ChangeModel(new Model((int)modelHash));
				return true;
			}

			Ped old = GetCoopPed(player);
			if (old == null || !old.Exists()) return false;
			Vector3 pos = old.Position;
			float heading = old.Heading;
			old.Delete();
			Ped np = World.CreatePed((int)modelHash, pos);
			if (np == null || !np.Exists()) return false;
			np.Heading = heading;
			np.BlockPermanentEvents = true;
			if (player == 2) spawnedPed = np;
			else if (player >= 3 && player <= 4 && extraPeds != null && (player - 3) < extraPeds.Length) extraPeds[player - 3] = np;
			return true;
		}
		catch (Exception ex)
		{
			UI.Notify("Falha ao trocar modelo: " + ex.Message);
			return false;
		}
	}

	// Troca o modelo do jogador alvo por um modelo aleatorio da lista.
	private void RandomCoopModel()
	{
		string[] names = { "player_zero", "player_one", "player_two", "s_m_y_cop_01",
			"g_m_y_ballaeast_01", "ig_lestercrest", "a_c_chop" };
		Ped ped = GetCoopPed(modelTargetPlayer);
		if (ped == null || !ped.Exists())
		{
			UI.Notify("~y~P" + modelTargetPlayer + " nao esta spawnado.");
			return;
		}
		int current = ped.Model.Hash;
		List<uint> options = new List<uint>();
		foreach (string n in names)
		{
			uint h = (uint)Function.Call<int>(unchecked((Hash)(-3292914402564945716L)), n);
			if ((int)h != current) options.Add(h);
		}
		if (options.Count == 0)
		{
			UI.Notify("Sem outros modelos.");
			return;
		}
		uint chosen = options[new Random().Next(options.Count)];
		if (ApplyCoopModel(modelTargetPlayer, chosen))
			UI.Notify("~g~P" + modelTargetPlayer + ": modelo trocado.");
		else
			UI.Notify("~r~Falha ao trocar modelo do P" + modelTargetPlayer + ".");
	}

	// Obtem o hash do modelo customizado configurado (ex.: bummy). Usa natives ja validadas neste mod.
	private uint GetBummyModelHash(bool notifyIfMissing)
	{
		string name = string.IsNullOrWhiteSpace(bummyModelName) ? "bummy" : bummyModelName.Trim();
		uint hash = (uint)Function.Call<int>(unchecked((Hash)(-3292914402564945716L)), name); // GET_HASH_KEY
		if (hash == 0)
		{
			if (notifyIfMissing) UI.Notify("~r~Nome de modelo invalido:~s~ " + name);
			return 0;
		}
		Function.Call(unchecked((Hash)(-7620891402436058964L)), hash); // REQUEST_MODEL
		int wait = 0;
		while (!Function.Call<bool>(unchecked((Hash)(-7447569096790455982L)), hash) && wait < 300)
		{
			Script.Yield();
			wait++;
		}
		if (!Function.Call<bool>(unchecked((Hash)(-7447569096790455982L)), hash))
		{
			if (notifyIfMissing)
				UI.Notify("~r~Modelo '" + name + "' nao encontrado.~s~ Instale o .yft convertido no GTA V (veja README).");
			return 0;
		}
		return hash;
	}

	private bool ApplyBummyToPlayer(int player, uint hash)
	{
		if (hash == 0) return false;
		Ped ped = GetCoopPed(player);
		if (ped == null || !ped.Exists()) return false;
		return ApplyCoopModel(player, hash);
	}

	private void ApplyBummyToTarget()
	{
		uint hash = GetBummyModelHash(true);
		if (hash == 0) return;
		if (ApplyBummyToPlayer(modelTargetPlayer, hash))
			UI.Notify("~g~P" + modelTargetPlayer + ": modelo '" + bummyModelName + "' aplicado.");
		else
			UI.Notify("~y~P" + modelTargetPlayer + " nao esta spawnado ( aperte ~b~N~s~ primeiro ).");
	}

	private void ApplyBummyToAllPlayers()
	{
		uint hash = GetBummyModelHash(true);
		if (hash == 0) return;
		int applied = 0;
		for (int p = 1; p <= numPlayers; p++)
		{
			if (ApplyBummyToPlayer(p, hash)) applied++;
		}
		if (applied > 0)
			UI.Notify("~g~Modelo '" + bummyModelName + "' aplicado em " + applied + " jogador(es).");
		else
			UI.Notify("~y~Nenhum jogador spawnado ( aperte ~b~N~s~ primeiro ).");
	}

	// Gira os modelos: P1 <- P2, P2 <- P3, P3 <- P1.
	private void RotateCoopModels()
	{
		uint[] h = new uint[4];
		for (int p = 1; p <= 3; p++)
		{
			Ped ped = GetCoopPed(p);
			if (ped == null || !ped.Exists())
			{
				UI.Notify("~y~P" + p + " nao esta spawnado. Spawn todos primeiro.");
				return;
			}
			h[p] = (uint)ped.Model.Hash;
		}
		bool ok = ApplyCoopModel(1, h[2]) & ApplyCoopModel(2, h[3]) & ApplyCoopModel(3, h[1]);
		UI.Notify(ok ? "~g~Personagens girados: P1<-P2<-P3<-P1" : "~r~Falha ao girar personagens.");
	}

	private void ChangePedModel()
	{
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_07a7: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			return;
		}
		string[] array = new string[8] { "player_zero", "player_one", "player_two", "a_c_chop", "ig_lestercrest", "ig_lamardavis", "s_m_y_cop_01", "g_m_y_ballaeast_01" };
		Model model = ((Entity)spawnedPed).Model;
		int hash = model.Hash;
		int[] array2 = new int[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array2[i] = Function.Call<int>(unchecked(unchecked((Hash)(-3292914402564945716L))), array[i]);
		}
		List<int> list = new List<int>();
		for (int j = 0; j < array2.Length; j++)
		{
			if (array2[j] != hash)
			{
				list.Add(j);
			}
		}
		if (list.Count == 0)
		{
			UI.Notify("No other models to change to.");
			return;
		}
		Random random = new Random();
		int num = list[random.Next(list.Count)];
		string text = array[num];
		int num2 = array2[num];
		Function.Call(unchecked(unchecked((Hash)(-7620891402436058964L))), (uint)num2);
		int num3 = 0;
		while (!Function.Call<bool>(unchecked(unchecked((Hash)(-7447569096790455982L))), (uint)num2) && num3 < 300)
		{
			Script.Yield();
			num3++;
		}
		if (!Function.Call<bool>(unchecked(unchecked((Hash)(-7447569096790455982L))), (uint)num2))
		{
			UI.Notify("Failed to load " + text + ". Using Michael.");
			text = "player_zero";
			num2 = 225514697;
			Function.Call(unchecked(unchecked((Hash)(-7620891402436058964L))), (uint)num2);
			while (!Function.Call<bool>(unchecked(unchecked((Hash)(-7447569096790455982L))), (uint)num2))
			{
				Script.Yield();
			}
		}
		SaveOutfit();
		Vector3 position = ((Entity)spawnedPed).Position;
		((Entity)spawnedPed).Delete();
		spawnedPed = World.CreatePed(num2, position);
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			UI.Notify("Ped creation failed after model change.");
			return;
		}
		lastSelectedModel = text;
		SaveSettings();
		UpdatePedBlip();
		spawnedPed.BlockPermanentEvents = true;
		Function.Call((Hash)1616366714517706933L, spawnedPed, 400);
		Function.Call((Hash)7743618636000454307L, spawnedPed, 400);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 3, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 33, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 48, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 107, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 146, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 117, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 157, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 208, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 226, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 229, true);
		Function.Call(unchecked(unchecked((Hash)(-5948256542791926255L))), spawnedPed, true, true);
		Function.Call(unchecked(unchecked((Hash)(-1452570157180153684L))), spawnedPed, false);
		Function.Call((Hash)7011436265342456540L, spawnedPed, 1000f);
		Function.Call((Hash)2767847656522943876L, spawnedPed, 1, true);
		string value = settings.GetValue("Player2Money", "Money");
		Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, int.TryParse(value, out var result) ? result : 0);
		Function.Call((Hash)6604407477447426083L, spawnedPed, false);
		Function.Call((Hash)7173112365129895767L, spawnedPed, false);
		Function.Call((Hash)7756369285497873698L, spawnedPed, 50000);
		Function.Call((Hash)4884243307403809085L, spawnedPed, 500000);
		Function.Call((Hash)4350590797670664571L, spawnedPed, 2);
		Function.Call((Hash)5592521861259579479L, spawnedPed, 0);
		Function.Call((Hash)8858501697828937398L, spawnedPed, 100);
		Function.Call(unchecked(unchecked((Hash)(-1421300284113336712L))), spawnedPed, true);
		Function.Call((Hash)8116279360099375049L, spawnedPed, 0, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 60, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 58, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 27, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 26, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 8, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 5, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 46, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 27, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 17, false);
		if (pedStatsItem.Index == 1)
		{
			showPedStats = true;
		}
		LoadOutfit();
		ownedWeapons.Clear();
		ownedWeapons.Add((WeaponHash)453432689);
		weaponCycleIndex = 0;
		currentEquippedWeapon = (WeaponHash)453432689;
		Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
		spawnedPed.Weapons.Give((WeaponHash)453432689, 250, true, true);
		Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, 453432689u, true);
	}

	private void TogglePedCamera()
	{
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		isPedCameraActive = !isPedCameraActive;
		if (!isPedCameraActive)
		{
			if (p2CamHandle != 0)
			{
				Function.Call((Hash)175562857184911236L, p2CamHandle, false);
				Function.Call((Hash)569060033405794044L, false, false, 0, true, false);
				Function.Call(unchecked(unchecked((Hash)(-8765965544174378263L))), p2CamHandle, false);
				p2CamHandle = 0;
			}
			UI.Notify("P2 Camera Disabled");
		}
		else
		{
			p2CamHandle = Function.Call<int>(unchecked(unchecked((Hash)(-4352696267611446977L))), "DEFAULT_SCRIPTED_CAMERA", true);
			Function.Call((Hash)5566862829459727406L, p2CamHandle, ((Entity)spawnedPed).Position.X, ((Entity)spawnedPed).Position.Y, ((Entity)spawnedPed).Position.Z);
			Function.Call(unchecked(unchecked((Hash)(-5675638381820719033L))), p2CamHandle, 60f);
			Function.Call(unchecked(unchecked((Hash)(-4069970946825105022L))), p2CamHandle, 0.225f);
			Function.Call(unchecked(unchecked((Hash)(-8350298819953304435L))), p2CamHandle, false);
			UI.Notify("P2 Camera Enabled");
		}
	}

	private float Lerp(float a, float b, float t)
	{
		return a + (b - a) * t;
	}

	private void UpdatePedCamera()
	{
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_009b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_07d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_07e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_07f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_07f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_07fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_07ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0804: Unknown result type (might be due to invalid IL or missing references)
		//IL_0809: Unknown result type (might be due to invalid IL or missing references)
		//IL_0592: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_05bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a2b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a30: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a6c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a71: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a73: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a75: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a7a: Unknown result type (might be due to invalid IL or missing references)
		if (!isPedCameraActive || p2CamHandle == 0 || (Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		if (isTopDownView)
		{
			Vector3 position = ((Entity)Game.Player.Character).Position;
			Vector3 val = (spawnedPed.IsInVehicle() ? ((Entity)spawnedPed.CurrentVehicle).Position : ((Entity)spawnedPed).Position);
			Vector3 val2 = (position + val) / 2f;
			float num = Math.Max(Vector3.Distance(position, val), 10f);
			float num2 = num * 0.5f;
			float num3 = num * 1.1f;
			Vector3 val3 = val2 + new Vector3(0f, 0f - num3, num2);
			Function.Call((Hash)5566862829459727406L, p2CamHandle, val3.X, val3.Y, val3.Z);
			Function.Call(unchecked(unchecked((Hash)(-624707616628602877L))), p2CamHandle, val2.X, val2.Y, val2.Z);
		}
		else if (spawnedPed.IsInVehicle() && (Entity)(object)spawnedPed.CurrentVehicle != (Entity)null)
		{
			float lastFrameTime = Game.LastFrameTime;
			if (isFirstPerson)
			{
				Function.Call(unchecked(unchecked((Hash)(-5675638381820719033L))), p2CamHandle, 70f);
				Function.Call((Hash)7035708528672633873L, p2CamHandle, spawnedPed, 31086, 0f, 0.1f, 0.05f, false);
				if (isNumPad8Pressed || isNumPad2Pressed || isNumPad4Pressed || isNumPad6Pressed)
				{
					camYaw = ((Entity)spawnedPed.CurrentVehicle).Heading;
					camPitch = 0f;
				}
				if (rightStickX < -0.1f)
				{
					camYaw += 120f * Math.Abs(rightStickX) * lastFrameTime;
				}
				else if (rightStickX > 0.1f)
				{
					camYaw -= 120f * Math.Abs(rightStickX) * lastFrameTime;
				}
				if (rightStickY > 0.1f)
				{
					camPitch = Math.Min(camPitch + 80f * rightStickY * lastFrameTime, 25f);
				}
				else if (rightStickY < -0.1f)
				{
					camPitch = Math.Max(camPitch + 80f * rightStickY * lastFrameTime, -60f);
				}
				if (isDriving)
				{
					float num4;
					for (num4 = ((Entity)spawnedPed.CurrentVehicle).Heading - camYaw; num4 > 180f; num4 -= 360f)
					{
					}
					for (; num4 < -180f; num4 += 360f)
					{
					}
					if (Math.Abs(num4) > 60f)
					{
						float num5 = num4 - (float)Math.Sign(num4) * 60f;
						camYaw += num5 * Math.Min(4f * lastFrameTime, 1f);
					}
				}
				Function.Call(unchecked(unchecked((Hash)(-8820521683432699129L))), p2CamHandle, camPitch, 0f, camYaw, 2);
				return;
			}
			Function.Call(unchecked(unchecked((Hash)(-6702838488145089150L))), p2CamHandle);
			Function.Call(unchecked(unchecked((Hash)(-5675638381820719033L))), p2CamHandle, 60f);
			if (isNumPad8Pressed || isNumPad2Pressed || isNumPad4Pressed || isNumPad6Pressed)
			{
				camYaw = ((Entity)spawnedPed.CurrentVehicle).Heading;
				camPitch = -10f;
			}
			else
			{
				if (rightStickX < -0.1f)
				{
					camYaw += 120f * Math.Abs(rightStickX) * lastFrameTime;
				}
				else if (rightStickX > 0.1f)
				{
					camYaw -= 120f * Math.Abs(rightStickX) * lastFrameTime;
				}
				if (rightStickY > 0.1f)
				{
					camPitch = Math.Min(camPitch + 80f * rightStickY * lastFrameTime, 25f);
				}
				else if (rightStickY < -0.1f)
				{
					camPitch = Math.Max(camPitch + 80f * rightStickY * lastFrameTime, -60f);
				}
			}
			float num6 = camYaw * (float)Math.PI / 180f;
			float num7 = camPitch * (float)Math.PI / 180f;
			float num8 = 8f;
			float num9 = num8 * (float)Math.Cos(num7);
			float num10 = num8 * (float)Math.Sin(0f - num7);
			float num11 = (float)Math.Sin(num6) * num9;
			float num12 = (0f - (float)Math.Cos(num6)) * num9;
			Vector3 val4 = new Vector3((float)Math.Cos(num6), (float)Math.Sin(num6), 0f);
			Vector3 val5 = ((Entity)spawnedPed.CurrentVehicle).Position + new Vector3(num11, num12, num10 + 1.6f) + val4 * 0.2f;
			Function.Call((Hash)5566862829459727406L, p2CamHandle, val5.X, val5.Y, val5.Z);
			Function.Call(unchecked(unchecked((Hash)(-8820521683432699129L))), p2CamHandle, camPitch, 0f, camYaw, 2);
		}
		else if (!isFirstPerson)
		{
			bool flag = isAiming || isFreeAiming;
			float num13 = 5f;
			float num14 = 1.5f;
			float lastFrameTime2 = Game.LastFrameTime;
			if (flag)
			{
				aimBlend = Math.Min(aimBlend + num13 * lastFrameTime2, 1f);
			}
			else
			{
				aimBlend = Math.Max(aimBlend - num14 * lastFrameTime2, 0f);
			}
			float num15 = Lerp(60f, 35f, aimBlend);
			Function.Call(unchecked(unchecked((Hash)(-5675638381820719033L))), p2CamHandle, num15);
			if (!isControllerConnected)
			{
				camYaw = ((Entity)spawnedPed).Heading;
			}
			float num16 = camYaw * (float)Math.PI / 180f;
			float num17 = camPitch * (float)Math.PI / 180f;
			float num18 = Lerp(3.5f, 2f, aimBlend);
			float num19 = Lerp(0.2f, 0.4f, aimBlend);
			float num20 = Lerp(0.55f, 0.75f, aimBlend);
			float num21 = num18 * (float)Math.Cos(num17);
			float num22 = num18 * (float)Math.Sin(0f - num17);
			float num23 = (float)Math.Sin(num16) * num21;
			float num24 = (0f - (float)Math.Cos(num16)) * num21;
			Vector3 val6 = new Vector3((float)Math.Cos(num16), (float)Math.Sin(num16), 0f);
			Vector3 val7 = ((Entity)spawnedPed).Position + new Vector3(num23, num24, num22 + num20) + val6 * num19;
			Function.Call((Hash)5566862829459727406L, p2CamHandle, val7.X, val7.Y, val7.Z);
			Function.Call(unchecked(unchecked((Hash)(-8820521683432699129L))), p2CamHandle, camPitch, 0f, camYaw, 2);
		}
		else
		{
			Function.Call(unchecked(unchecked((Hash)(-6702838488145089150L))), p2CamHandle);
			float lastFrameTime3 = Game.LastFrameTime;
			if (rightStickX < -0.1f)
			{
				camYaw += 120f * Math.Abs(rightStickX) * lastFrameTime3;
			}
			else if (rightStickX > 0.1f)
			{
				camYaw -= 120f * Math.Abs(rightStickX) * lastFrameTime3;
			}
			if (rightStickY > 0.1f)
			{
				camPitch = Math.Min(camPitch + 80f * rightStickY * lastFrameTime3, 25f);
			}
			else if (rightStickY < -0.1f)
			{
				camPitch = Math.Max(camPitch + 80f * rightStickY * lastFrameTime3, -60f);
			}
			float num25;
			for (num25 = camYaw - ((Entity)spawnedPed).Heading; num25 > 180f; num25 -= 360f)
			{
			}
			for (; num25 < -180f; num25 += 360f)
			{
			}
			if (Math.Abs(num25) > 80f)
			{
				float num26 = num25 - (float)Math.Sign(num25) * 80f;
				Ped val8 = spawnedPed;
				((Entity)val8).Heading = ((Entity)val8).Heading + num26 * Math.Min(8f * lastFrameTime3, 1f);
			}
			Ped val9 = spawnedPed;
			((Entity)val9).Heading = ((Entity)val9).Heading + num25 * Math.Min(4f * lastFrameTime3, 1f);
			Vector3 boneCoord = spawnedPed.GetBoneCoord((Bone)31086);
			float num27 = camYaw * (float)Math.PI / 180f;
			Vector3 val10 = new Vector3((0f - (float)Math.Sin(num27)) * 0.08f, (float)Math.Cos(num27) * 0.08f, 0f);
			Vector3 val11 = boneCoord + val10;
			Function.Call(unchecked(unchecked((Hash)(-5675638381820719033L))), p2CamHandle, 70f);
			Function.Call((Hash)5566862829459727406L, p2CamHandle, val11.X, val11.Y, val11.Z);
			Function.Call(unchecked(unchecked((Hash)(-8820521683432699129L))), p2CamHandle, camPitch, 0f, camYaw, 2);
		}
	}

	private void HandleAutoRespawns()
	{
		// Hotfix: desativado temporariamente (evitar crash por native invalida).
	}

	private void ApplyCoopRelationsAndPoliceSafety()
	{
		try
		{
			Ped p1 = Game.Player.Character;
			if ((Entity)(object)p1 == (Entity)null || !((Entity)p1).Exists()) return;
			int p1Group = p1.RelationshipGroup;
			bool coopActive = ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists()) || (extraExists != null && ((extraExists.Length > 0 && extraExists[0]) || (extraExists.Length > 1 && extraExists[1])));
			if (!coopActive) return;

			// Evita PVP entre players ativar policia/wanted (usando API gerenciada + natives seguros)
			try { Game.Player.IgnoredByPolice = true; } catch { }
			try { Game.Player.WantedLevel = 0; } catch { }

			// P2: respeita toggle PVP para dano entre P1/P2
			if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists())
			{
				int p2Group = Function.Call<int>((Hash)9060627034653941508L, spawnedPed);
				int rel = isPlayerEnemy ? 5 : 1;
				Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), rel, p2Group, p1Group);
				Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), rel, p1Group, p2Group);
			}

			// P3/P4: amigaveis entre si e com P1/P2
			if (extraPeds != null)
			{
				for (int i = 0; i < MAX_EXTRA; i++)
				{
					Ped ped = extraPeds[i];
					if (ped == null || !ped.Exists()) continue;
					int g = ped.RelationshipGroup;
					Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 1, g, p1Group);
					Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 1, p1Group, g);
					if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists())
					{
						int p2Group = Function.Call<int>((Hash)9060627034653941508L, spawnedPed);
						Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 1, g, p2Group);
						Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 1, p2Group, g);
					}
					for (int j = i + 1; j < MAX_EXTRA; j++)
					{
						Ped other = extraPeds[j];
						if (other == null || !other.Exists()) continue;
						int g2 = other.RelationshipGroup;
						Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 1, g, g2);
						Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 1, g2, g);
					}
				}
			}
		}
		catch { }
	}

	private void TogglePlayerAsEnemy()
	{
		if (!((Entity)(object)spawnedPed == (Entity)null))
		{
			int num = Function.Call<int>((Hash)9060627034653941508L, spawnedPed);
			int relationshipGroup = Game.Player.Character.RelationshipGroup;
			if (!isPlayerEnemy)
			{
				Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 5, num, relationshipGroup);
				Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 5, relationshipGroup, num);
				isPlayerEnemy = true;
				UI.Notify("PVP");
			}
			else
			{
				Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 0, num, relationshipGroup);
				Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 0, relationshipGroup, num);
				isPlayerEnemy = false;
				UI.Notify("Non-PVP");
			}
		}
	}

	private void RefreshControllerList()
	{
		try
		{
			controllerSelectionMenu.Clear();
			UIMenuItem uIMenuItem = new UIMenuItem("Refresh Controller List");
			controllerSelectionMenu.AddItem(uIMenuItem);
			uIMenuItem.Activated += (UIMenu sender, UIMenuItem uIMenuItem4) =>
			{
				RefreshControllerList();
			};
			availableControllers.Clear();
			DirectInput directInput = new DirectInput();
			try
			{
				IList<DeviceInstance> devices = directInput.GetDevices(DeviceType.Gamepad, DeviceEnumerationFlags.AllDevices);
				IList<DeviceInstance> devices2 = directInput.GetDevices(DeviceType.Joystick, DeviceEnumerationFlags.AllDevices);
				availableControllers.AddRange(devices);
				availableControllers.AddRange(devices2);
			}
			catch (Exception)
			{
				UI.Notify("Error: Failed to detect controllers");
			}
			finally
			{
				directInput.Dispose();
			}
			if (availableControllers.Count == 0)
			{
				UIMenuItem item = new UIMenuItem("No controllers detected");
				controllerSelectionMenu.AddItem(item);
			}
			else
			{
				for (int num = 0; num < availableControllers.Count; num++)
				{
					string text = num + 1 + ": " + availableControllers[num].ProductName;
					UIMenuItem uIMenuItem2 = new UIMenuItem(text);
					controllerSelectionMenu.AddItem(uIMenuItem2);
					int controllerIndex = num;
					uIMenuItem2.Activated += (UIMenu sender, UIMenuItem uIMenuItem4) =>
					{
						selectedControllerIndex = controllerIndex;
						ConnectToSelectedController();
					};
				}
			}
			UIMenuItem uIMenuItem3 = new UIMenuItem("Back to Main Menu");
			controllerSelectionMenu.AddItem(uIMenuItem3);
			uIMenuItem3.Activated += (UIMenu sender, UIMenuItem uIMenuItem4) =>
			{
				controllerSelectionMenu.Visible = false;
				mainMenu.Visible = true;
			};
			controllerSelectionMenu.RefreshIndex();
		}
		catch (Exception)
		{
			UI.Notify("Error: Failed to load controller list");
		}
	}

	private void ConnectToSelectedController()
	{
		if (selectedControllerIndex < 0 || selectedControllerIndex >= availableControllers.Count)
		{
			return;
		}
		try
		{
			if (controller != null)
			{
				try
				{
					controller.Unacquire();
				}
				catch
				{
				}
				try
				{
					controller.Dispose();
				}
				catch
				{
				}
				controller = null;
			}
			isControllerConnected = false;
			if (directInput != null)
			{
				directInput.Dispose();
			}
			directInput = new DirectInput();
			DeviceInstance deviceInstance = availableControllers[selectedControllerIndex];
			selectedControllerProductGuid = deviceInstance.ProductGuid;
			p2ControllerInstanceGuid = deviceInstance.InstanceGuid;
			controller = new Joystick(directInput, deviceInstance.InstanceGuid);
			controller.Properties.BufferSize = 128;
			controller.Acquire();
			isControllerConnected = true;
			controllerState = new JoystickState();
			previousControllerState = new JoystickState();
			UI.Notify("Controller Connected: " + deviceInstance.ProductName);
			TryAutoDetectAndBlockP2Slot();
			controllerSelectionMenu.Visible = false;
			mainMenu.Visible = true;
		}
		catch (Exception ex)
		{
			UI.Notify("Controller Connection Failed: " + ex.Message);
			isControllerConnected = false;
			selectedControllerProductGuid = Guid.Empty;
		}
	}

	private void ToggleMenu()
	{
		mainMenu.Visible = !mainMenu.Visible;
	}

	private void AddMenuItems()
	{
		UIMenuItem controllerSelectItem = new UIMenuItem("Select Controller", "Choose which controller to use for Player 2");
		mainMenu.AddItem(controllerSelectItem);
		invincibilityToggleItem = new UIMenuListItem("Toggle Invincibility", new List<object> { "Off", "On" }, 0);
		mainMenu.AddItem(invincibilityToggleItem);
		modelsMenu = menuPool.AddSubMenu(mainMenu, "Models");

		// Submenu "Trocar Personagem" (P1 / P2 / P3)
		UIMenu swapMenu = menuPool.AddSubMenu(mainMenu, "Trocar Personagem");
		UIMenuListItem modelTargetItem = new UIMenuListItem("Jogador", new List<object> { "P1", "P2", "P3" }, modelTargetPlayer - 1, "Jogador afetado pela troca de modelo");
		swapMenu.AddItem(modelTargetItem);
		UIMenuItem randomModelItem = new UIMenuItem("Trocar modelo (aleatorio)");
		swapMenu.AddItem(randomModelItem);
		UIMenuItem nameModelItem = new UIMenuItem("Digitar nome do modelo", "Ex: player_zero, s_m_y_cop_01");
		swapMenu.AddItem(nameModelItem);
		UIMenuItem rotateModelsItem = new UIMenuItem("Girar peds P1<-P2<-P3<-P1");
		swapMenu.AddItem(rotateModelsItem);
		UIMenuItem bummyTargetItem = new UIMenuItem("Aplicar Bummy no jogador alvo", "Aplica o modelo customizado (Bummy) no P1/P2/P3 selecionado em 'Jogador'.");
		swapMenu.AddItem(bummyTargetItem);
		UIMenuItem bummyAllItem = new UIMenuItem("Aplicar Bummy em todos (P1-P4)", "Aplica o modelo customizado (Bummy) em todos os jogadores spawnados.");
		swapMenu.AddItem(bummyAllItem);
		UIMenuListItem keyboardTargetItem = new UIMenuListItem("Teclado controla", new List<object> { "P1", "P2", "P3" }, keyboardTargetPlayer - 1, "Qual jogador recebe os comandos U/H/Y/J do teclado");
		swapMenu.AddItem(keyboardTargetItem);
		UIMenuItem controlSchemeItem = new UIMenuItem("Aplicar controles: P1=Pad1+Teclado/Mouse, P2=Pad2, P3=Pad3/P4", "Reatribui automaticamente os gamepads e recalcula bloqueio XInput (P2/P3/P4 bloqueados, P1 livre).");
		swapMenu.AddItem(controlSchemeItem);
		UIMenuItem swapXInputSlotItem = new UIMenuItem("Trocar slot XInput bloqueado do P2", "Se P1/P2 conflitam, troque o slot bloqueado do P2.");
		swapMenu.AddItem(swapXInputSlotItem);
		UIMenuItem swapP3XInputSlotItem = new UIMenuItem("Trocar slot XInput bloqueado do P3", "Se P3 mexer P1 ou ficar sem conexao (3-4 players XInput), troque o slot do P3.");
		swapMenu.AddItem(swapP3XInputSlotItem);
		UIMenuItem swapP4XInputSlotItem = new UIMenuItem("Trocar slot XInput bloqueado do P4", "Se P4 mexer P1 ou ficar sem conexao (4 players XInput), troque o slot do P4.");
		swapMenu.AddItem(swapP4XInputSlotItem);
		modelTargetItem.OnListChanged += (UIMenuListItem sender, int idx) => { modelTargetPlayer = idx + 1; };
		keyboardTargetItem.OnListChanged += (UIMenuListItem sender, int idx) =>
		{
			keyboardTargetPlayer = idx + 1;
			UI.Notify("~b~Teclado controla:~s~ P" + keyboardTargetPlayer);
		};
		swapMenu.OnItemSelect += (UIMenu sender, UIMenuItem item, int idx) =>
		{
			if (item == randomModelItem) RandomCoopModel();
			else if (item == nameModelItem)
			{
				string name = Game.GetUserInput(20);
				if (!string.IsNullOrEmpty(name))
				{
					uint hash = (uint)Function.Call<int>(unchecked((Hash)(-3292914402564945716L)), name);
					if (ApplyCoopModel(modelTargetPlayer, hash))
						UI.Notify("~g~P" + modelTargetPlayer + ": modelo '" + name + "' aplicado.");
					else
						UI.Notify("~r~Modelo '" + name + "' invalido.");
				}
			}
			else if (item == rotateModelsItem) RotateCoopModels();
			else if (item == bummyTargetItem) ApplyBummyToTarget();
			else if (item == bummyAllItem) ApplyBummyToAllPlayers();
			else if (item == controlSchemeItem)
			{
				manualP2XInputSlot = -999;
				manualExtraXInputSlots[0] = -999;
				manualExtraXInputSlots[1] = -999;
				AutoAssignPlayerControllers();
				TryAutoDetectAndBlockP2Slot();
				AssignExtraGamepads();
				UI.Notify("~g~Controles reaplicados.~s~ P1 livre, P2/P3/P4 bloqueados no XInput (se usar XInputBlock4P).");
			}
			else if (item == swapXInputSlotItem)
			{
				SwapP2XInputBlockedSlot();
				AssignExtraGamepads();
			}
			else if (item == swapP3XInputSlotItem)
			{
				SwapP3XInputBlockedSlot();
				AssignExtraGamepads();
			}
			else if (item == swapP4XInputSlotItem)
			{
				SwapP4XInputBlockedSlot();
				AssignExtraGamepads();
			}
		};
		swapMenu.RefreshIndex();

		movementModeToggleItem = new UIMenuListItem("Toggle Movement Mode", new List<object> { "Rotating", "Alternative", "SA" }, 0);
		mainMenu.AddItem(movementModeToggleItem);
		drivingModeToggleItem = new UIMenuListItem("Toggle Driving Mode", new List<object> { "Classic", "Alternative" }, 0);
		mainMenu.AddItem(drivingModeToggleItem);
		aimModeItem = new UIMenuListItem("Controller Aim Mode", new List<object> { "Lock-On", "Free Aim" }, 1, "Lock-On uses numpad-style target locking. Free Aim uses right stick.");
		mainMenu.AddItem(aimModeItem);
		laserToggleItem = new UIMenuListItem("Toggle LaserSight", new List<object> { "Off", "On" }, 0);
		mainMenu.AddItem(laserToggleItem);
		UIMenuListItem uIMenuListItem = new UIMenuListItem("Freeâ€‘Aim Crosshair", new List<object> { "Off", "On" }, 1);
		mainMenu.AddItem(uIMenuListItem);
		uIMenuListItem.OnListChanged += (UIMenuListItem sender, int index) =>
		{
			aimCrosshairEnabled = index == 1;
			SaveSettings();
		};
		pedStatsItem = new UIMenuListItem("Player 2 Stats", new List<object> { "Off", "On" }, 0);
		mainMenu.AddItem(pedStatsItem);
		indicatorsMenu = menuPool.AddSubMenu(mainMenu, "Indicators");
		List<object> list = new List<object>();
		list.Add("Disabled");
		list.Add("Only Player 2");
		list.Add("Both Players");
		List<object> items = list;
		indicatorModeItem = new UIMenuListItem("Indicator Mode", items, 0);
		indicatorsMenu.AddItem(indicatorModeItem);
		List<object> list2 = new List<object>();
		list2.Add("White");
		list2.Add("Red");
		list2.Add("Blue");
		list2.Add("Green");
		list2.Add("Yellow");
		list2.Add("Pink");
		List<object> items2 = list2;
		indicator1ColorItem = new UIMenuListItem("Player 1 Color", items2, 0);
		indicatorsMenu.AddItem(indicator1ColorItem);
		indicator2ColorItem = new UIMenuListItem("Player 2 Color", items2, 1);
		indicatorsMenu.AddItem(indicator2ColorItem);
		indicatorsMenu.OnListChange += (UIMenu sender, UIMenuListItem item, int index) =>
		{
			if (item == indicatorModeItem)
			{
				currentIndicatorMode = (IndicatorMode)index;
			}
			else if (item == indicator1ColorItem)
			{
				SetColorFromString(index, ref indicator1ColorR, ref indicator1ColorG, ref indicator1ColorB);
			}
			else if (item == indicator2ColorItem)
			{
				SetColorFromString(index, ref indicator2ColorR, ref indicator2ColorG, ref indicator2ColorB);
			}
			SaveSettings();
		};
		appearanceMenu = menuPool.AddSubMenu(mainMenu, "Appearance");
		List<string> list3 = new List<string>();
		for (int num = 1; num <= 100; num++)
		{
			list3.Add(num.ToString());
		}
		skinItem = new UIMenuListItem("1. Change Skin", new List<object>(list3), 0);
		appearanceMenu.AddItem(skinItem);
		topItem = new UIMenuListItem("2. Change Top", new List<object>(list3), 0);
		appearanceMenu.AddItem(topItem);
		bottomItem = new UIMenuListItem("3. Change Bottom", new List<object>(list3), 0);
		appearanceMenu.AddItem(bottomItem);
		feetItem = new UIMenuListItem("4. Change Feet", new List<object>(list3), 0);
		appearanceMenu.AddItem(feetItem);
		glovesItem = new UIMenuListItem("5. Change Gloves", new List<object>(list3), 0);
		appearanceMenu.AddItem(glovesItem);
		accessoriesItem = new UIMenuListItem("6. Change Accessories", new List<object>(list3), 0);
		appearanceMenu.AddItem(accessoriesItem);
		secondTopItem = new UIMenuListItem("7. Change 2ndTop", new List<object>(list3), 0);
		appearanceMenu.AddItem(secondTopItem);
		hairItem = new UIMenuListItem("8. Change Hair", new List<object>(list3), 0);
		appearanceMenu.AddItem(hairItem);
		beardItem = new UIMenuListItem("9. Change Beard", new List<object>(list3), 0);
		appearanceMenu.AddItem(beardItem);
		decalsItem = new UIMenuListItem("10. Change Decals", new List<object>(list3), 0);
		appearanceMenu.AddItem(decalsItem);
		teethItem = new UIMenuListItem("11. Change Teeths", new List<object>(list3), 0);
		appearanceMenu.AddItem(teethItem);
		objectItem = new UIMenuListItem("12. Change Object", new List<object>(list3), 0);
		appearanceMenu.AddItem(objectItem);
		compItem = new UIMenuListItem("13. Change Comp", new List<object>(list3), 0);
		appearanceMenu.AddItem(compItem);
		UIMenuItem saveOutfitItem = new UIMenuItem("Save Outfit");
		appearanceMenu.AddItem(saveOutfitItem);
		UIMenuItem loadOutfitItem = new UIMenuItem("Load Outfit");
		appearanceMenu.AddItem(loadOutfitItem);
		appearanceMenu.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			if (item == saveOutfitItem)
			{
				SaveOutfit();
			}
			else if (item == loadOutfitItem)
			{
				LoadOutfit();
			}
		};
		appearanceMenu.RefreshIndex();
		modelsMenu.OnMenuOpen += ModelsMenu_OnMenuOpen;
		UIMenuItem modelNameInput = new UIMenuItem("Change Ped Model by Name", "Type the model name to transform spawnedPed");
		modelsMenu.AddItem(modelNameInput);
		List<object> list4 = new List<object>();
		list4.Add("Horizontal");
		list4.Add("Vertical");
		weaponsMenu = new UIMenu("Weapons", "Select a weapon");
		menuPool.Add(weaponsMenu);
		UIMenuItem weaponsMenuItem = new UIMenuItem("Weapons");
		mainMenu.AddItem(weaponsMenuItem);
		mainMenu.BindMenuToItem(weaponsMenu, weaponsMenuItem);
		PopulateWeaponMenu();
		mainMenu.RefreshIndex();
		mainMenu.OnItemSelect += MainMenu_OnItemSelect;
		mainMenu.OnListChange += MainMenu_OnListChange;
		appearanceMenu.OnListChange += (UIMenu sender, UIMenuListItem item, int index) =>
		{
			int styleNumber = index + 1;
			switch (item.Text)
			{
			case "1. Change Skin":
				ChangeSkin(styleNumber);
				break;
			case "2. Change Top":
				ChangeTop(styleNumber);
				break;
			case "3. Change Bottom":
				ChangeBottom(styleNumber);
				break;
			case "4. Change Feet":
				ChangeFeet(styleNumber);
				break;
			case "5. Change Gloves":
				ChangeGloves(styleNumber);
				break;
			case "6. Change Accessories":
				ChangeAccessories(styleNumber);
				break;
			case "7. Change 2ndTop":
				Change2ndTop(styleNumber);
				break;
			case "8. Change Hair":
				ChangeHair(styleNumber);
				break;
			case "9. Change Beard":
				ChangeBeard(styleNumber);
				break;
			case "10. Change Decals":
				ChangeDecals(styleNumber);
				break;
			case "11. Change Teeths":
				ChangeTeeths(styleNumber);
				break;
			case "12. Change Object":
				ChangeObject(styleNumber);
				break;
			case "9. Change Comp":
				ChangeComp(styleNumber);
				break;
			}
		};
		mainMenu.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			if (item == weaponsMenuItem)
			{
				weaponsMenu.Visible = true;
			}
			else if (item == controllerSelectItem)
			{
				mainMenu.Visible = false;
				RefreshControllerList();
				controllerSelectionMenu.Visible = true;
			}
		};
		modelsMenu.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			if (item == modelNameInput)
			{
				string userInput = Game.GetUserInput(20);
				if (!string.IsNullOrEmpty(userInput))
				{
					ChangePedModelByText(userInput);
				}
				else
				{
					UI.Notify("Invalid model name entered.");
				}
			}
		};
		emotesMenu = menuPool.AddSubMenu(mainMenu, "Emotes");
		UIMenu uIMenu = menuPool.AddSubMenu(emotesMenu, "Gestures");
		UIMenu uIMenu2 = menuPool.AddSubMenu(emotesMenu, "Dances");
		UIMenu uIMenu3 = menuPool.AddSubMenu(emotesMenu, "Actions");
		UIMenu uIMenu4 = menuPool.AddSubMenu(emotesMenu, "Workouts");
		UIMenu uIMenu5 = menuPool.AddSubMenu(emotesMenu, "Miscellaneous");
		List<string> list5 = new List<string>();
		list5.Add("WORLD_HUMAN_HANG_OUT_STREET");
		list5.Add("WORLD_HUMAN_MUSCLE_FLEX");
		list5.Add("WORLD_HUMAN_COP_IDLES");
		list5.Add("WORLD_HUMAN_CHEERING");
		list5.Add("WORLD_HUMAN_CLIPBOARD");
		List<string> list6 = list5;
		List<string> list7 = new List<string>();
		list7.Add("WORLD_HUMAN_STRIP_WATCH_STAND");
		list7.Add("WORLD_HUMAN_PARTYING");
		list7.Add("WORLD_HUMAN_DANCING");
		list7.Add("WORLD_HUMAN_CHEERING");
		list7.Add("WORLD_HUMAN_STRIP_CLUB_DANCE");
		list7.Add("WORLD_HUMAN_STRIP_CLUB_POLE_DANCE");
		list7.Add("WORLD_HUMAN_HUMAN_STATUE");
		List<string> list8 = list7;
		List<string> list9 = new List<string>();
		list9.Add("WORLD_HUMAN_STAND_MOBILE");
		list9.Add("WORLD_HUMAN_SMOKING");
		list9.Add("WORLD_HUMAN_PICNIC");
		list9.Add("WORLD_HUMAN_BUM_WASH");
		list9.Add("WORLD_HUMAN_AA_COFFEE");
		list9.Add("WORLD_HUMAN_BUM_FREEWAY");
		list9.Add("WORLD_HUMAN_BINOCULARS");
		list9.Add("WORLD_HUMAN_BUM_SLUMPED");
		List<string> list10 = list9;
		List<string> list11 = new List<string>();
		list11.Add("WORLD_HUMAN_MUSCLE_FLEX");
		list11.Add("WORLD_HUMAN_PUSH_UPS");
		list11.Add("WORLD_HUMAN_SIT_UPS");
		list11.Add("WORLD_HUMAN_YOGA");
		list11.Add("PROP_HUMAN_MUSCLE_CHIN_UPS");
		List<string> list12 = list11;
		List<string> list13 = new List<string>();
		list13.Add("WORLD_HUMAN_MAID_CLEAN");
		list13.Add("WORLD_HUMAN_WELDING");
		list13.Add("WORLD_HUMAN_GARDENER_LEAF_BLOWER");
		list13.Add("WORLD_HUMAN_JANITOR");
		list13.Add("WORLD_HUMAN_MUSICIAN");
		List<string> list14 = list13;
		foreach (string item in list6)
		{
			uIMenu.AddItem(new UIMenuItem(item));
		}
		foreach (string item2 in list8)
		{
			uIMenu2.AddItem(new UIMenuItem(item2));
		}
		foreach (string item3 in list10)
		{
			uIMenu3.AddItem(new UIMenuItem(item3));
		}
		foreach (string item4 in list12)
		{
			uIMenu4.AddItem(new UIMenuItem(item4));
		}
		foreach (string item5 in list14)
		{
			uIMenu5.AddItem(new UIMenuItem(item5));
		}
		uIMenu.RefreshIndex();
		uIMenu2.RefreshIndex();
		uIMenu3.RefreshIndex();
		uIMenu4.RefreshIndex();
		uIMenu5.RefreshIndex();
		uIMenu.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			string text = item.Text;
			PlayAnimation(text);
		};
		uIMenu2.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			string text = item.Text;
			PlayAnimation(text);
		};
		uIMenu3.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			string text = item.Text;
			PlayAnimation(text);
		};
		uIMenu4.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			string text = item.Text;
			PlayAnimation(text);
		};
		uIMenu5.OnItemSelect += (UIMenu sender, UIMenuItem item, int index) =>
		{
			string text = item.Text;
			PlayAnimation(text);
		};
		mainMenu.RefreshIndex();
	}

	private void PlayAnimation(string animationName)
	{
		if ((Entity)(object)spawnedPed != (Entity)null && Function.Call<bool>(unchecked(unchecked((Hash)(-7387383988179580405L))), spawnedPed))
		{
			Function.Call((Hash)5786374414059643463L, spawnedPed, 0, 0);
		}
		Function.Call((Hash)1452976313881078745L, spawnedPed, animationName, 0, true);
	}

	private void SetColorFromString(int colorIndex, ref int r, ref int g, ref int b)
	{
		switch (colorIndex)
		{
		case 0:
			r = 255;
			g = 255;
			b = 255;
			break;
		case 1:
			r = 255;
			g = 0;
			b = 0;
			break;
		case 2:
			r = 0;
			g = 120;
			b = 255;
			break;
		case 3:
			r = 0;
			g = 255;
			b = 0;
			break;
		case 4:
			r = 255;
			g = 255;
			b = 0;
			break;
		case 5:
			r = 255;
			g = 105;
			b = 180;
			break;
		default:
			r = 255;
			g = 255;
			b = 255;
			break;
		}
	}

	private void DrawIndicators()
	{
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_0212: Unknown result type (might be due to invalid IL or missing references)
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		//IL_0218: Unknown result type (might be due to invalid IL or missing references)
		//IL_0228: Unknown result type (might be due to invalid IL or missing references)
		//IL_022d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0232: Unknown result type (might be due to invalid IL or missing references)
		if (currentIndicatorMode != IndicatorMode.Disabled)
		{
			if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists() && ((Entity)spawnedPed).IsAlive && (currentIndicatorMode == IndicatorMode.OnlyTwo || currentIndicatorMode == IndicatorMode.Both))
			{
				Vector3 position = ((Entity)spawnedPed).Position;
				Vector3 val = position + new Vector3(0f, 0f, 1.6f);
				Function.Call((Hash)2902427857584726153L, new InputArgument[24]
				{
					3,
					val.X,
					val.Y,
					val.Z,
					0,
					0,
					0,
					0,
					0,
					0,
					0.3f,
					0.3f,
					0.3f,
					indicator2ColorR,
					indicator2ColorG,
					indicator2ColorB,
					100,
					false,
					true,
					2,
					false,
					(string)null,
					(string)null,
					false
				});
			}
			if (currentIndicatorMode == IndicatorMode.Both && (Entity)(object)Game.Player.Character != (Entity)null && ((Entity)Game.Player.Character).Exists() && ((Entity)Game.Player.Character).IsAlive)
			{
				Vector3 position2 = ((Entity)Game.Player.Character).Position;
				Vector3 val2 = position2 + new Vector3(0f, 0f, 1.6f);
				Function.Call((Hash)2902427857584726153L, new InputArgument[24]
				{
					3,
					val2.X,
					val2.Y,
					val2.Z,
					0,
					0,
					0,
					0,
					0,
					0,
					0.3f,
					0.3f,
					0.3f,
					indicator1ColorR,
					indicator1ColorG,
					indicator1ColorB,
					100,
					false,
					true,
					2,
					false,
					(string)null,
					(string)null,
					false
				});
			}
		}
	}

	private void ModelsMenu_OnMenuOpen(UIMenu sender)
	{
		if (animalModels != null || missionCharacterModels != null || servicesModels != null || pedsModels != null || gangsModels != null || legendsModels != null)
		{
			return;
		}
		animalModels = new List<string>
		{
			"A_C_Cat_01", "A_C_Boar", "A_C_Chickenhawk", "A_C_Chimp", "A_C_Cow", "A_C_Coyote", "A_C_Pug", "A_C_Crow", "A_C_Deer", "A_C_Fish",
			"A_C_Hen", "A_C_Dolphin", "A_C_Humpback", "A_C_Westy", "A_C_Husky", "A_C_Mtlion", "A_C_Pig", "A_C_Pigeon", "A_C_Rabbit_01", "A_C_Rat",
			"A_C_Killerwhale", "A_C_Retriever", "A_C_Rhesus", "A_C_Rottweiler", "A_C_Seagull", "A_C_SharkTiger", "A_C_Shepherd", "A_C_Humpback", "A_C_Cormorant"
		};
		missionCharacterModels = new List<string>
		{
			"IG_Abigail", "IG_Ashley", "IG_Barry", "IG_Brad", "IG_DaveNorton", "IG_Dom", "IG_Fabien", "IG_JimmyBoston", "IG_JimmyDiSanto", "IG_Josef",
			"IG_Josh", "IG_KarenDaniels", "IG_Lazlow", "IG_LesterCrest", "IG_LifeInvader", "IG_LS_Tourist", "IG_Manuel", "IG_MaryAnn", "IG_Maude", "IG_Michelle",
			"IG_Milton", "IG_Molly", "IG_MrsPhillips", "IG_Paper", "IG_Patricia", "IG_Solomon", "IG_SteveHains", "IG_Stretch", "IG_Tanisha", "IG_Tonya",
			"IG_TracyDisanto", "IG_Wade"
		};
		servicesModels = new List<string> { "s_m_y_cop_01", "s_m_y_swat_01", "s_m_y_marine_01", "s_m_y_marine_02", "s_m_y_marine_03", "s_m_y_army_01", "s_m_y_army_02" };
		pedsModels = new List<string> { "S_M_Y_Hwaycop_01", "S_M_Y_Sheriff_01", "S_M_M_Paramedic_01", "S_M_Y_Fireman_01" };
		gangsModels = new List<string> { "G_M_Y_BallaSout_01", "G_M_Y_BallaSout_02", "G_M_Y_BallaOrig_01", "G_M_Y_BallaOrig_02", "G_M_Y_BallaEast_01", "G_M_Y_FamCA_01", "G_M_Y_FamDNF_01", "G_M_Y_FamFor_01", "G_M_Y_FamDNF_02" };
		legendsModels = new List<string> { "PLAYER_ONE", "PLAYER_TWO", "PLAYER_ZERO" };
		animalModelsMenu = menuPool.AddSubMenu(modelsMenu, "Animals");
		missionCharactersMenu = menuPool.AddSubMenu(modelsMenu, "Mission Characters");
		servicesMenu = menuPool.AddSubMenu(modelsMenu, "Services");
		pedsMenu = menuPool.AddSubMenu(modelsMenu, "Peds");
		gangsMenu = menuPool.AddSubMenu(modelsMenu, "Gangs");
		legendsMenu = menuPool.AddSubMenu(modelsMenu, "Legends");
		foreach (string animalModel in animalModels)
		{
			UIMenuItem item = new UIMenuItem(animalModel);
			animalModelsMenu.AddItem(item);
		}
		foreach (string missionCharacterModel in missionCharacterModels)
		{
			UIMenuItem item2 = new UIMenuItem(missionCharacterModel);
			missionCharactersMenu.AddItem(item2);
		}
		foreach (string servicesModel in servicesModels)
		{
			UIMenuItem item3 = new UIMenuItem(servicesModel);
			servicesMenu.AddItem(item3);
		}
		foreach (string pedsModel in pedsModels)
		{
			UIMenuItem item4 = new UIMenuItem(pedsModel);
			pedsMenu.AddItem(item4);
		}
		foreach (string gangsModel in gangsModels)
		{
			UIMenuItem item5 = new UIMenuItem(gangsModel);
			gangsMenu.AddItem(item5);
		}
		foreach (string legendsModel in legendsModels)
		{
			UIMenuItem item6 = new UIMenuItem(legendsModel);
			legendsMenu.AddItem(item6);
		}
		animalModelsMenu.RefreshIndex();
		missionCharactersMenu.RefreshIndex();
		servicesMenu.RefreshIndex();
		pedsMenu.RefreshIndex();
		gangsMenu.RefreshIndex();
		legendsMenu.RefreshIndex();
		animalModelsMenu.OnItemSelect += ModelsMenu_OnItemSelect;
		missionCharactersMenu.OnItemSelect += ModelsMenu_OnItemSelect;
		servicesMenu.OnItemSelect += ModelsMenu_OnItemSelect;
		pedsMenu.OnItemSelect += ModelsMenu_OnItemSelect;
		gangsMenu.OnItemSelect += ModelsMenu_OnItemSelect;
		legendsMenu.OnItemSelect += ModelsMenu_OnItemSelect;
	}

	private void ModelsMenu_OnItemSelect(UIMenu sender, UIMenuItem selectedItem, int index)
	{
		ChangePedModelByName(selectedItem.Text);
	}

	private void ChangePedModelByName(string modelName)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_040d: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null)
		{
			return;
		}
		Model val = new Model(modelName);
		if (!val.IsValid)
		{
			UI.Notify("Model Doesn't Exist: " + modelName);
			return;
		}
		val.Request(1000);
		if (!val.IsLoaded)
		{
			UI.Notify("Model Doesn't Exist: " + modelName);
			return;
		}
		LoadOutfit();
		Vector3 position = ((Entity)spawnedPed).Position;
		((Entity)spawnedPed).Delete();
		spawnedPed = World.CreatePed(val, position);
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			UI.Notify("Model Doesn't Exist: " + modelName);
			PlayerTwoExists = false;
			return;
		}
		spawnedPed.BlockPermanentEvents = true;
		UpdatePedBlip();
		lastSelectedModel = modelName;
		SaveSettings();
		Function.Call((Hash)1616366714517706933L, spawnedPed, 400);
		Function.Call((Hash)7743618636000454307L, spawnedPed, 400);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 32, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 33, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 130, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 208, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 117, false);
		Function.Call((Hash)2767847656522943876L, spawnedPed, 1, true);
		Function.Call((Hash)8116279360099375049L, spawnedPed, 0, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 60, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 58, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 27, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 26, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 8, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 5, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 46, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 3, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 17, false);
		Function.Call(unchecked(unchecked((Hash)(-5948256542791926255L))), spawnedPed, true, true);
		string value = settings.GetValue("Player2Money", "Money");
		Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, int.TryParse(value, out var result) ? result : 0);
		ownedWeapons.Clear();
		ownedWeapons.Add((WeaponHash)453432689);
		weaponCycleIndex = 0;
		currentEquippedWeapon = (WeaponHash)453432689;
		Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
		spawnedPed.Weapons.Give((WeaponHash)453432689, 250, true, true);
		Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, 453432689u, true);
	}

	private void ChangePedModelByText(string modelName)
	{
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b4: Unknown result type (might be due to invalid IL or missing references)
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			return;
		}
		modelName = modelName.Trim().ToLowerInvariant();
		int num = Function.Call<int>(unchecked(unchecked((Hash)(-3292914402564945716L))), modelName);
		Function.Call(unchecked(unchecked((Hash)(-7620891402436058964L))), (uint)num);
		int num2 = 0;
		while (!Function.Call<bool>(unchecked(unchecked((Hash)(-7447569096790455982L))), (uint)num) && num2 < 300)
		{
			Script.Yield();
			num2++;
		}
		if (!Function.Call<bool>(unchecked(unchecked((Hash)(-7447569096790455982L))), (uint)num))
		{
			UI.Notify("Model not found: " + modelName);
			return;
		}
		Vector3 position = ((Entity)spawnedPed).Position;
		((Entity)spawnedPed).Delete();
		spawnedPed = World.CreatePed(num, position);
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			UI.Notify("Could not spawn ped with model: " + modelName);
			PlayerTwoExists = false;
			return;
		}
		UpdatePedBlip();
		lastSelectedModel = modelName;
		SaveSettings();
		spawnedPed.BlockPermanentEvents = true;
		Function.Call((Hash)1616366714517706933L, spawnedPed, 400);
		Function.Call((Hash)7743618636000454307L, spawnedPed, 400);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 32, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 33, false);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 130, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 208, true);
		Function.Call((Hash)1807067481085428835L, spawnedPed, 117, false);
		Function.Call((Hash)2767847656522943876L, spawnedPed, 1, true);
		Function.Call((Hash)8116279360099375049L, spawnedPed, 0, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 60, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 58, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 27, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 26, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 8, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 5, false);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 46, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 3, true);
		Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), spawnedPed, 17, false);
		Function.Call(unchecked(unchecked((Hash)(-5948256542791926255L))), spawnedPed, true, true);
		string value = settings.GetValue("Player2Money", "Money");
		Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, int.TryParse(value, out var result) ? result : 0);
		for (int i = 0; i <= 12; i++)
		{
			Function.Call((Hash)2750315038012726912L, spawnedPed, i, 0, 0, 0);
		}
		Function.Call(unchecked(unchecked((Hash)(-3635964867217379578L))), spawnedPed);
		ownedWeapons.Clear();
		ownedWeapons.Add((WeaponHash)453432689);
		weaponCycleIndex = 0;
		currentEquippedWeapon = (WeaponHash)453432689;
		Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
		spawnedPed.Weapons.Give((WeaponHash)453432689, 250, true, true);
		Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, 453432689u, true);
	}

	private void ChangeSkin(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 0, styleNumber - 1, 0, 0);
	}

	private void ChangeTop(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 3, styleNumber - 1, 0, 0);
	}

	private void ChangeBottom(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 4, styleNumber - 1, 0, 0);
	}

	private void ChangeGloves(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 5, styleNumber - 1, 0, 0);
	}

	private void ChangeFeet(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 6, styleNumber - 1, 0, 0);
	}

	private void ChangeAccessories(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 8, styleNumber - 1, 0, 0);
	}

	private void Change2ndTop(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 11, styleNumber - 1, 0, 0);
	}

	private void ChangeHair(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 2, styleNumber - 1, 0, 0);
	}

	private void ChangeBeard(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 1, styleNumber - 1, 0, 0);
	}

	private void ChangeDecals(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 10, styleNumber - 1, 0, 0);
	}

	private void ChangeTeeths(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 7, styleNumber - 1, 0, 0);
	}

	private void ChangeObject(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 9, styleNumber - 1, 0, 0);
	}

	private void ChangeComp(int styleNumber)
	{
		Function.Call((Hash)2750315038012726912L, spawnedPed, 12, styleNumber - 1, 0, 0);
	}

	private void PopulateWeaponMenu()
	{
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Invalid comparison between Unknown and I4
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Expected I4, but got Unknown
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0132: Unknown result type (might be due to invalid IL or missing references)
		weaponsMenu.Clear();
		Dictionary<string, List<WeaponHash>> dictionary = new Dictionary<string, List<WeaponHash>>();
		foreach (WeaponHash value in Enum.GetValues(typeof(WeaponHash)))
		{
			if ((int)value != -1569615261 && Function.Call<bool>(unchecked(unchecked((Hash)(-7819250512159361869L))), (uint)(int)value))
			{
				string weaponCategory = GetWeaponCategory(value);
				if (!dictionary.ContainsKey(weaponCategory))
				{
					dictionary[weaponCategory] = new List<WeaponHash>();
				}
				dictionary[weaponCategory].Add(value);
			}
		}
		foreach (KeyValuePair<string, List<WeaponHash>> item2 in dictionary)
		{
			string key = item2.Key;
			List<WeaponHash> weaponsInGroup = item2.Value;
			UIMenu uIMenu = new UIMenu(key, "Select a weapon");
			menuPool.Add(uIMenu);
			UIMenuItem uIMenuItem = new UIMenuItem(key);
			weaponsMenu.AddItem(uIMenuItem);
			weaponsMenu.BindMenuToItem(uIMenu, uIMenuItem);
			foreach (WeaponHash item3 in weaponsInGroup)
			{
				UIMenuItem item = new UIMenuItem(((object)item3).ToString());
				uIMenu.AddItem(item);
			}
			uIMenu.RefreshIndex();
			uIMenu.OnItemSelect += (UIMenu sender, UIMenuItem uIMenuItem2, int index) =>
			{
				//IL_0019: Unknown result type (might be due to invalid IL or missing references)
				//IL_001e: Unknown result type (might be due to invalid IL or missing references)
				//IL_0025: Unknown result type (might be due to invalid IL or missing references)
				//IL_0030: Unknown result type (might be due to invalid IL or missing references)
				if (index >= 0 && index < weaponsInGroup.Count)
				{
					WeaponHash val2 = weaponsInGroup[index];
					GivePedWeapon(val2);
					UI.Notify("Weapon spawned: " + val2);
				}
			};
		}
		weaponsMenu.RefreshIndex();
	}

	private string GetWeaponCategory(WeaponHash weapon)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		if (knownWeaponCategories.TryGetValue(weapon, out var value))
		{
			return value;
		}
		string text = ((object)weapon).ToString().ToUpper();
		if (text.Contains("PISTOL"))
		{
			return "Pistols";
		}
		if (text.Contains("SMG") || text.Contains("MICROSMG"))
		{
			return "SMGs";
		}
		if (text.Contains("RIFLE") && !text.Contains("SNIPER"))
		{
			return "Rifles";
		}
		if (text.Contains("SNIPER") || text.Contains("SNIPERRIFLE"))
		{
			return "Sniper Rifles";
		}
		if (text.Contains("SHOTGUN"))
		{
			return "Shotguns";
		}
		if (text.Contains("MINIGUN") || text.Contains("RAILGUN") || text.Contains("GRENADELAUNCHER") || text.Contains("RPG") || text.Contains("HOMINGLAUNCHER") || text.Contains("FLARE"))
		{
			return "Heavy Weapons";
		}
		if (text.Contains("GRENADE") || text.Contains("MOLOTOV") || text.Contains("STICKYBOMB") || text.Contains("PROXMINE") || text.Contains("SMOKEGRENADE") || text.Contains("PIPEBOMB"))
		{
			return "Throwables";
		}
		if (text.Contains("KNIFE") || text.Contains("BAT") || text.Contains("CROWBAR") || text.Contains("HATCHET") || text.Contains("MACHETE") || text.Contains("WRENCH") || text.Contains("HAMMER") || text.Contains("GOLFCLUB") || text.Contains("NIGHTSTICK") || text.Contains("SWITCHBLADE") || text.Contains("BOTTLE") || text.Contains("DAGGER") || text.Contains("POOLCUE"))
		{
			return "Melee";
		}
		if (text.Contains("STUNGUN") || text.Contains("FLASHLIGHT"))
		{
			return "Miscellaneous";
		}
		return "Other Weapons";
	}

	private void DrawFreeAimCrosshair(Vector3 aimWorldPos)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected Obj, but got Unknown
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Expected Obj, but got Unknown
		OutputArgument val = new OutputArgument();
		OutputArgument val2 = new OutputArgument();
		if (Function.Call<bool>((Hash)3812348786834502901L, aimWorldPos.X, aimWorldPos.Y, aimWorldPos.Z, (InputArgument)(object)val, (InputArgument)(object)val2))
		{
			float result = val.GetResult<float>();
			float result2 = val2.GetResult<float>();
			if (result >= 0f && result <= 1f && result2 >= 0f && result2 <= 1f)
			{
				Function.Call((Hash)4206795403398567152L, result, result2, 0.00225f, 0.004f, 255, 255, 255, 200);
			}
		}
	}

	private void MainMenu_OnItemSelect(UIMenu sender, UIMenuItem selectedItem, int index)
	{
		if (selectedItem == invincibilityToggleItem)
		{
			ToggleInvincibility();
		}
		else if (selectedItem == laserToggleItem)
		{
			ToggleLaser();
		}
		else if (selectedItem == pedStatsItem)
		{
			switch (pedStatsItem.Index)
			{
			case 0:
				showPedStats = false;
				break;
			case 1:
				showPedStats = true;
				break;
			}
		}
		SaveSettings();
	}

	private void MainMenu_OnListChange(UIMenu sender, UIMenuListItem listItem, int index)
	{
		SaveSettings();
		if (listItem == movementModeToggleItem)
		{
			ToggleMovementMode(index);
		}
		else if (listItem == drivingModeToggleItem)
		{
			ToggleDrivingMode(index);
		}
		else if (listItem == aimModeItem)
		{
			currentAimMode = ((index != 0) ? AimMode.FreeAim : AimMode.LockOn);
			UI.Notify("Controller Aim Mode: " + currentAimMode);
			SaveSettings();
		}
	}

	private void ToggleDrivingMode(int index)
	{
		switch (index)
		{
		case 0:
			isAlternativeDrivingMode = false;
			currentDrivingMode = DrivingMode.Classic;
			break;
		case 1:
			isAlternativeDrivingMode = true;
			currentDrivingMode = DrivingMode.Alternative;
			break;
		}
		UI.Notify("Driving mode set to " + (isAlternativeDrivingMode ? "Alternative" : "Classic"));
	}

	private void ToggleMovementMode(int index)
	{
		switch (index)
		{
		case 0:
			currentMovementMode = MovementMode.Rotating;
			break;
		case 1:
			currentMovementMode = MovementMode.Alternative;
			break;
		case 2:
			currentMovementMode = MovementMode.SA;
			break;
		}
	}

	private void ToggleInvincibility()
	{
		if ((Entity)(object)spawnedPed != (Entity)null)
		{
			bool flag = invincibilityToggleItem.Index == 1;
			((Entity)spawnedPed).IsInvincible = flag;
			UI.Notify("Invincibility " + (flag ? "enabled" : "disabled") + " for Player2.");
		}
	}

	private void ToggleLaser()
	{
		if ((Entity)(object)spawnedPed != (Entity)null)
		{
			LaserAim = !LaserAim;
			UI.Notify("LaserSight " + (LaserAim ? "enabled" : "disabled") + " for Player2.");
		}
	}

	private void GivePedWeapon(WeaponHash weapon)
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Expected I4, but got Unknown
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_0095: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		if (!((Entity)(object)spawnedPed == (Entity)null) && ((Entity)spawnedPed).Exists())
		{
			if (!ownedWeapons.Contains(weapon))
			{
				ownedWeapons.Add(weapon);
			}
			Function.Call(unchecked(unchecked((Hash)(-982355270909245965L))), spawnedPed, true);
			spawnedPed.Weapons.Give(weapon, 250, true, true);
			Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), spawnedPed, (uint)(int)weapon, true);
			currentEquippedWeapon = weapon;
		}
	}

	private void RemoveAllWeaponsExcept(Ped ped, WeaponHash weaponToKeep)
	{
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		if (!((Entity)(object)ped != (Entity)null))
		{
			return;
		}
		foreach (WeaponHash value in Enum.GetValues(typeof(WeaponHash)))
		{
			if (value != weaponToKeep)
			{
				ped.Weapons.Remove(value);
			}
		}
	}

	private void SyncP2VitalsWithP1()
	{
		try
		{
			if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists() || ((Entity)spawnedPed).IsDead) return;
			Ped p1 = Game.Player.Character;
			if ((Entity)(object)p1 == (Entity)null || !((Entity)p1).Exists()) return;

			int targetMax = ((Entity)p1).MaxHealth;
			if (targetMax < 200) targetMax = 200;
			int targetHealth = ((Entity)p1).Health;
			if (targetHealth > targetMax) targetHealth = targetMax;

			// SET_PED_MAX_HEALTH native skipped (compat crash on this build)
			if (((Entity)spawnedPed).MaxHealth != targetMax) ((Entity)spawnedPed).MaxHealth = targetMax;
			if (((Entity)spawnedPed).Health != targetHealth) ((Entity)spawnedPed).Health = targetHealth;

			int p1Armor = 0;
			int p2Armor = 0;
			try { p1Armor = p1.Armor; } catch { }
			try { p2Armor = spawnedPed.Armor; } catch { }
			if (p2Armor != p1Armor) { try { spawnedPed.Armor = p1Armor; } catch { } }
		}
		catch { }
	}

	private void ShowPedStats()
	{
		if (!((Entity)(object)spawnedPed == (Entity)null) && ((Entity)spawnedPed).Exists())
		{
			float num = ((Entity)spawnedPed).Health;
			float num2 = ((Entity)spawnedPed).MaxHealth;
			float num3 = Math.Max(0f, Math.Min(1f, num / num2));
			float num4 = 0.01f;
			float num5 = 0.01f;
			float num6 = 0.12f;
			float num7 = 0.018f;
			Function.Call((Hash)4206795403398567152L, num4 + num6 * 0.5f, num5 + num7 * 0.5f, num6, num7, 40, 40, 40, 150);
			int num8 = (int)(180f * (1f - num3));
			int num9 = (int)(180f * num3);
			int num10 = 0;
			float num11 = num6 * num3;
			Function.Call((Hash)4206795403398567152L, num4 + num11 * 0.5f, num5 + num7 * 0.5f, num11, num7, num8, num9, num10, 180);
			int num12 = Function.Call<int>((Hash)4569205681148115687L, spawnedPed);
			DrawText("Money: $" + num12, num4, num5 + 0.03f, 0.35f, 255, 255, 255, 200);
		}
	}

	private void DrawText(string text, float x, float y, float scale, int r, int g, int b, int a)
	{
		Function.Call((Hash)7412968334783068634L, 0);
		Function.Call((Hash)560759698880214217L, scale, scale);
		Function.Call(unchecked(unchecked((Hash)(-4725643803099155390L))), r, g, b, a);
		Function.Call((Hash)5070073224473199441L, 0, 0, 0, 0, 0);
		Function.Call((Hash)4906112297440653222L, 0, 0, 0, 0, 0);
		Function.Call((Hash)2671724955187806462L);
		Function.Call((Hash)2736978246810207435L, "STRING");
		Function.Call((Hash)7789129354908300458L, text);
		Function.Call(unchecked(unchecked((Hash)(-3674552073055540649L))), x, y);
	}

	private void ToggleCrouch()
	{
		if (!((Entity)(object)spawnedPed != (Entity)null))
		{
			return;
		}
		if (!isCrouching)
		{
			Function.Call((Hash)7972635428772450029L, "move_ped_crouched");
			while (!Function.Call<bool>(unchecked(unchecked((Hash)(-4257582536886376016L))), "move_ped_crouched"))
			{
				Script.Wait(100);
			}
			Function.Call(unchecked(unchecked((Hash)(-5797657820774978577L))), spawnedPed, "move_ped_crouched", 0.25f);
			Function.Call(unchecked(unchecked((Hash)(-8589571964800369710L))), spawnedPed, true, "DEFAULT_ACTION");
			isCrouching = true;
		}
		else
		{
			Function.Call(unchecked(unchecked((Hash)(-6164042450715612628L))), spawnedPed, 0.25f);
			Function.Call(unchecked(unchecked((Hash)(-8589571964800369710L))), spawnedPed, false, "DEFAULT_ACTION");
			isCrouching = false;
		}
	}

	private void CheckMoneyPickup()
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		int num = Function.Call<int>((Hash)4569205681148115687L, spawnedPed);
		Vector3 position = ((Entity)spawnedPed).Position;
		bool flag = false;
		Ped[] array = World.GetNearbyPeds(position, 1f);
		foreach (Ped val in array)
		{
			if (!((Entity)val).IsAlive && !((Entity)val).IsPersistent && (Entity)(object)val != (Entity)(object)spawnedPed && !collectedCorpses.Contains(((Entity)val).Handle))
			{
				int num2 = new Random().Next(5, 31);
				num += num2;
				Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, num);
				collectedCorpses.Add(((Entity)val).Handle);
				flag = true;
			}
		}
		int gameTime = Game.GameTime;
		if ((flag || num != lastSavedMoney) && gameTime - lastMoneySaveTime > 2000)
		{
			settings.SetValue("Player2Money", "Money", num.ToString());
			settings.Save();
			lastSavedMoney = num;
			lastMoneySaveTime = gameTime;
		}
	}

	private void SaveOutfit()
	{
		settings.SetValue<int>("Appearance", "Skin", skinItem.Index);
		settings.SetValue<int>("Appearance", "Top", topItem.Index);
		settings.SetValue<int>("Appearance", "Bottom", bottomItem.Index);
		settings.SetValue<int>("Appearance", "Feet", feetItem.Index);
		settings.SetValue<int>("Appearance", "Gloves", glovesItem.Index);
		settings.SetValue<int>("Appearance", "Accessories", accessoriesItem.Index);
		settings.SetValue<int>("Appearance", "SecondTop", secondTopItem.Index);
		settings.SetValue<int>("Appearance", "Hair", hairItem.Index);
		settings.SetValue<int>("Appearance", "Beard", beardItem.Index);
		settings.SetValue<int>("Appearance", "Decals", decalsItem.Index);
		settings.SetValue<int>("Appearance", "Teeths", teethItem.Index);
		settings.SetValue<int>("Appearance", "Object", objectItem.Index);
		settings.SetValue<int>("Appearance", "Comp", compItem.Index);
		settings.Save();
		UI.Notify("Outfit saved!");
	}

	private void LoadOutfit()
	{
		if ((Entity)(object)spawnedPed == (Entity)null || !((Entity)spawnedPed).Exists())
		{
			UI.Notify("No ped spawned to load outfit on!");
			return;
		}
		int value = settings.GetValue<int>("Appearance", "Skin", 0);
		int value2 = settings.GetValue<int>("Appearance", "Top", 0);
		int value3 = settings.GetValue<int>("Appearance", "Bottom", 0);
		int value4 = settings.GetValue<int>("Appearance", "Feet", 0);
		int value5 = settings.GetValue<int>("Appearance", "Gloves", 0);
		int value6 = settings.GetValue<int>("Appearance", "Accessories", 0);
		int value7 = settings.GetValue<int>("Appearance", "SecondTop", 0);
		int value8 = settings.GetValue<int>("Appearance", "Hair", 0);
		int value9 = settings.GetValue<int>("Appearance", "Beard", 0);
		int value10 = settings.GetValue<int>("Appearance", "Decals", 0);
		int value11 = settings.GetValue<int>("Appearance", "Teeths", 0);
		int value12 = settings.GetValue<int>("Appearance", "Object", 0);
		int value13 = settings.GetValue<int>("Appearance", "Comp", 0);
		skinItem.Index = value;
		topItem.Index = value2;
		bottomItem.Index = value3;
		feetItem.Index = value4;
		glovesItem.Index = value5;
		accessoriesItem.Index = value6;
		secondTopItem.Index = value7;
		hairItem.Index = value8;
		beardItem.Index = value9;
		decalsItem.Index = value10;
		teethItem.Index = value11;
		objectItem.Index = value12;
		compItem.Index = value13;
		Function.Call((Hash)2750315038012726912L, spawnedPed, 0, value, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 3, value2, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 4, value3, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 6, value4, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 5, value5, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 8, value6, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 11, value7, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 2, value8, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 1, value9, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 10, value10, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 7, value11, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 9, value12, 0, 0);
		Function.Call((Hash)2750315038012726912L, spawnedPed, 12, value13, 0, 0);
		UI.Notify("Outfit loaded!");
	}

	private void SaveSettings()
	{
		settings.SetValue<int>("Menu", "Invincibility", invincibilityToggleItem.Index);
		settings.SetValue<int>("Menu", "MovementMode", movementModeToggleItem.Index);
		settings.SetValue<int>("Menu", "DrivingMode", drivingModeToggleItem.Index);
		settings.SetValue<int>("Menu", "LaserSight", laserToggleItem.Index);
		settings.SetValue<bool>("Options", "AimCrosshair", aimCrosshairEnabled);
		settings.SetValue<int>("Options", "NumPlayers", numPlayers);
		settings.SetValue<int>("Menu", "ShowStats", pedStatsItem.Index);
		settings.SetValue<int>("Menu", "AimMode", (int)currentAimMode);
		settings.SetValue("Menu", "LastModel", lastSelectedModel);
		settings.SetValue<int>("Indicators", "Mode", (int)currentIndicatorMode);
		settings.SetValue<int>("Indicators", "Color1Index", indicator1ColorItem.Index);
		settings.SetValue<int>("Indicators", "Color2Index", indicator2ColorItem.Index);
		settings.SetValue<int>("Indicators", "Color1R", indicator1ColorR);
		settings.SetValue<int>("Indicators", "Color1G", indicator1ColorG);
		settings.SetValue<int>("Indicators", "Color1B", indicator1ColorB);
		settings.SetValue<int>("Indicators", "Color2R", indicator2ColorR);
		settings.SetValue<int>("Indicators", "Color2G", indicator2ColorG);
		settings.SetValue<int>("Indicators", "Color2B", indicator2ColorB);
		settings.Save();
	}

	private void LoadSettings()
	{
		settings = ScriptSettings.Load(settingsFilePath);
		if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists())
		{
			string value = settings.GetValue("Player2Money", "Money");
			if (int.TryParse(value, out var result))
			{
				Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, result);
			}
			else
			{
				Function.Call(unchecked(unchecked((Hash)(-6212550696827043403L))), spawnedPed, 0);
			}
		}
		invincibilityToggleItem.Index = settings.GetValue<int>("Menu", "Invincibility", 0);
		movementModeToggleItem.Index = settings.GetValue<int>("Menu", "MovementMode", 0);
		drivingModeToggleItem.Index = settings.GetValue<int>("Menu", "DrivingMode", 0);
		currentAimMode = (AimMode)settings.GetValue<int>("Menu", "AimMode", 1);
		lastSelectedModel = settings.GetValue("Menu", "LastModel", "michael");
		try
		{
			bummyModelName = settings.GetValue("CustomModels", "BummyModel", "bummy");
			autoApplyBummyOnSpawn = settings.GetValue("CustomModels", "AutoApplyBummy", false);
		}
		catch { bummyModelName = "bummy"; autoApplyBummyOnSpawn = false; }
		if (aimModeItem != null)
		{
			aimModeItem.Index = (int)currentAimMode;
		}
		laserToggleItem.Index = settings.GetValue<int>("Menu", "LaserSight", 0);
		aimCrosshairEnabled = settings.GetValue<bool>("Options", "AimCrosshair", true);
		pedStatsItem.Index = settings.GetValue<int>("Menu", "ShowStats", 0);
		currentIndicatorMode = (IndicatorMode)settings.GetValue<int>("Indicators", "Mode", 0);
		if (indicatorModeItem != null)
		{
			indicatorModeItem.Index = (int)currentIndicatorMode;
		}
		if (indicator1ColorItem != null)
		{
			indicator1ColorItem.Index = settings.GetValue<int>("Indicators", "Color1Index", 0);
			SetColorFromString(indicator1ColorItem.Index, ref indicator1ColorR, ref indicator1ColorG, ref indicator1ColorB);
		}
		if (indicator2ColorItem != null)
		{
			indicator2ColorItem.Index = settings.GetValue<int>("Indicators", "Color2Index", 1);
			SetColorFromString(indicator2ColorItem.Index, ref indicator2ColorR, ref indicator2ColorG, ref indicator2ColorB);
		}
		if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists())
		{
			LoadOutfit();
		}
	}
}






