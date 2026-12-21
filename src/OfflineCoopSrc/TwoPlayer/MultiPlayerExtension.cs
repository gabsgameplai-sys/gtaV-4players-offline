// MultiPlayerExtension.cs - Extensao 3/4 jogadores (P3/P4)
// Baseado no protocolo de shared memory existente do Offline Coop V1.9
using System;
using System.Collections.Generic;
using SharpDX.DirectInput;
using GTA;
using GTA.Math;
using GTA.Native;
using System.Windows.Forms;

namespace TwoPlayer;

public partial class Main
{
	// --- Configuracao ---
	private int numPlayers = 2;
	private const int MAX_EXTRA = 2; // P3 e P4

	// --- Estado dos jogadores extras ---
	private Ped[] extraPeds = new Ped[MAX_EXTRA];
	private int[] extraCamHandles = new int[MAX_EXTRA];
	private bool[] extraExists = new bool[MAX_EXTRA];
	private Blip[] extraBlips = new Blip[MAX_EXTRA];

	// Qual jogador secundario esta sendo exibido na viewport 2 (-1 = P2, 0 = P3, 1 = P4)
	private int activeSecondaryIndex = -1;
	private int activeCamHandle = 0;

	// --- Estado de teclado P3 (U/H/Y/J + I/O/P) ---
	private bool p3Fwd, p3Back, p3Left, p3Right;
	// --- Estado de teclado P4 (setas + Ctrl/Shift/Alt direitos) ---
	private bool p4Fwd, p4Back, p4Left, p4Right;

	// --- Gamepads fisicos por player extra (DirectInput, independente do P2) ---
	private DirectInput extraDirectInput;
	private Joystick[] extraJoysticks = new Joystick[MAX_EXTRA];
	private JoystickState[] extraStates = new JoystickState[MAX_EXTRA];
	private JoystickState[] extraPrevStates = new JoystickState[MAX_EXTRA];
	private Guid[] extraProductGuids = new Guid[MAX_EXTRA];
	private int[] extraPovNeutral = new int[MAX_EXTRA] { -999, -999 };
	private bool[] extraWasMoving = new bool[MAX_EXTRA];
	private int lastGamepadAssignCheck = -1;
	private bool extraControllersInitialized;

	// Auto-respawn (10s) para P3/P4
	private int[] extraDeathTimes = new int[MAX_EXTRA] { -1, -1 };
	private const int EXTRA_RESPAWN_DELAY_MS = 10000;
	private int[] extraArrestTimes = new int[MAX_EXTRA] { -1, -1 };
	private const int EXTRA_ARREST_RESPAWN_DELAY_MS = 15000;

	private DateTime lastViewSwitch = DateTime.MinValue;
	private const int VIEW_SWITCH_COOLDOWN_MS = 400;

	// Hash nativos (mesmos usados pelo mod original)
	private const long HASH_CREATE_CAM = -4352696267611446977L;
	private const long HASH_SET_CAM_COORDS = 5566862829459727406L;
	private const long HASH_SET_CAM_ACTIVE = 175562857184911236L;
	private const long HASH_DESTROY_CAM = -8765965544174378263L;
	private const long HASH_TASK_MOVE_TO_COORD = -2924147101113880693L;
	private const long HASH_DOES_CAM_EXIST = -6365501523852348146L;

	// POINT_CAM_AT real (0xAA8E46C16AA48532 como signed long)
	private const long HASH_POINT_CAM_AT_REAL = -624707616628602877L;

	private void InitMultiPlayer()
	{
		string s = settings.GetValue("Options", "NumPlayers", "2");
		if (!int.TryParse(s, out numPlayers) || numPlayers < 2 || numPlayers > 4)
		{
			numPlayers = 2;
		}
		if (numPlayers > 2)
		{
			UI.Notify("~g~Extended Co-op~s~: " + numPlayers + " jogadores. P3/P4 prontos.");
		}
	}

	// Atribui controles DirectInput fisicos aos jogadores extras.
	// Usa DirectInput (igual ao P2) para evitar o hook do XInputBlock.
	// Pega os controles na ordem em que aparecem, pulando o ja usado pelo P2.
	private void AssignExtraGamepads()
	{
		if (numPlayers <= 2) return;
		try
		{
			if (extraDirectInput == null)
			{
				extraDirectInput = new DirectInput();
				extraControllersInitialized = true;
			}

			IList<DeviceInstance> pads = extraDirectInput.GetDevices(DeviceType.Gamepad, DeviceEnumerationFlags.AllDevices);
			IList<DeviceInstance> sticks = extraDirectInput.GetDevices(DeviceType.Joystick, DeviceEnumerationFlags.AllDevices);
			List<DeviceInstance> all = new List<DeviceInstance>();
			all.AddRange(pads);
			all.AddRange(sticks);

			// Identifica os devices exatos do P1 e P2 (InstanceGuid) para nao usar
			// os mesmos controles. Isso e importante quando os controles sao do mesmo
			// modelo (ProductGuid igual).
			Guid p1Guid = p1ControllerInstanceGuid;
			Guid p2Guid = p2ControllerInstanceGuid;
			List<DeviceInstance> free = new List<DeviceInstance>();
			foreach (DeviceInstance d in all)
			{
				if (p1Guid != Guid.Empty && d.InstanceGuid == p1Guid) continue; // P1 (jogo)
				if (p2Guid != Guid.Empty && d.InstanceGuid == p2Guid) continue; // P2
				free.Add(d);
			}

			int need = numPlayers - 2;
			for (int i = 0; i < need; i++)
			{
				if (i >= free.Count)
				{
					ReleaseExtraJoystick(i);
					continue;
				}

				DeviceInstance dev = free[i];
				if (extraProductGuids[i] == dev.InstanceGuid && extraJoysticks[i] != null)
					continue; // ja conectado nesse dispositivo

				ReleaseExtraJoystick(i);
				try
				{
					Joystick js = new Joystick(extraDirectInput, dev.InstanceGuid);
					js.Properties.BufferSize = 128;
					js.Acquire();
					extraJoysticks[i] = js;
					extraStates[i] = new JoystickState();
					extraPrevStates[i] = new JoystickState();
					extraProductGuids[i] = dev.InstanceGuid;
					UI.Notify("~b~Jogador " + (i + 3) + ":~s~ gamepad '" + dev.ProductName + "' conectado.");
				}
				catch (Exception ex)
				{
					UI.Notify("~y~Jogador " + (i + 3) + " falhou: " + ex.Message);
				}
			}
		}
		catch (Exception ex)
		{
			UI.Notify("Erro ao atribuir gamepads: " + ex.Message);
		}
	}

	private void ReleaseExtraJoystick(int i)
	{
		if (extraJoysticks[i] != null)
		{
			try { extraJoysticks[i].Unacquire(); } catch { }
			try { extraJoysticks[i].Dispose(); } catch { }
			extraJoysticks[i] = null;
		}
		extraStates[i] = null;
		extraPrevStates[i] = null;
		extraProductGuids[i] = Guid.Empty;
		extraPovNeutral[i] = -999;
		extraWasMoving[i] = false;
	}

	// Processa gamepads fisicos dos jogadores extras (chamado todo frame).
	private void UpdateExtraGamepads()
	{
		if (numPlayers <= 2) return;

		// Reatribui a cada 2 segundos (lida com conectado/desconectado)
		int now = Environment.TickCount;
		if (lastGamepadAssignCheck < 0 || now - lastGamepadAssignCheck > 2000)
		{
			lastGamepadAssignCheck = now;
			AssignExtraGamepads();
		}

		for (int i = 0; i < numPlayers - 2; i++)
		{
			if (!IsExtraPedAlive(i)) continue;
			Joystick js = extraJoysticks[i];
			if (js == null) continue;

			try
			{
				if (extraStates[i] != null) extraPrevStates[i] = extraStates[i];
				js.Poll();
				JoystickState st = js.GetCurrentState();
				extraStates[i] = st;
				JoystickState prev = extraPrevStates[i] ?? new JoystickState();

				// Movimento: stick esquerdo (DirectInput X/Y)
				float sx = ApplyDIDeadzone(st.X, 7849);
				float sy = ApplyDIDeadzone(st.Y, 7849);
				float fx = sx;
				float fy = -sy; // DirectInput Y cresce para baixo; inverter para frente=+

				// POV / DPad como alternativa (centesimos de grau).
				// Alguns controles reportam 0 no centro (outros 60000). O valor neutro
				// e detectado na primeira leitura para nao interpretar "0" como "cima".
				if (st.PointOfViewControllers != null && st.PointOfViewControllers.Length > 0)
				{
					int pov = st.PointOfViewControllers[0];
					if (extraPovNeutral[i] == -999) extraPovNeutral[i] = pov;
					int neutral = extraPovNeutral[i];
					if (pov != neutral && pov != -1 && pov != 65535)
					{
						if (pov == 27000 || pov == 31500 || pov == 22500) fx -= 1f; // esquerda
						if (pov == 9000 || pov == 4500 || pov == 13500) fx += 1f;  // direita
						if (pov == 0 || pov == 4500 || pov == 31500) fy += 1f;     // cima
						if (pov == 18000 || pov == 13500 || pov == 22500) fy -= 1f;// baixo
					}
				}

				// Direcao relativa a camera (mesmo padrao do P2). Usar o ForwardVector
				// do proprio ped cria um loop de realimentacao e faz o ped girar.
				if (fx != 0f || fy != 0f)
				{
					Ped ped = extraPeds[i];
					bool sprint = st.Buttons != null && st.Buttons.Length > 10 && st.Buttons[10]; // RB
					float speed = sprint ? 4f : 1.5f;
					Vector3 camDir = GameplayCamera.Direction;
					Vector3 camRight = Vector3.Cross(camDir, Vector3.WorldUp);
					camDir.Normalize();
					camRight.Normalize();
					Vector3 dir = camDir * fy + camRight * fx;
					if (dir.Length() > 1f) dir.Normalize();
					Vector3 target = ((Entity)ped).Position + dir * (0.5f * speed);
					Function.Call(unchecked((Hash)HASH_TASK_MOVE_TO_COORD),
						ped.Handle, target.X, target.Y, target.Z, speed, -1, ped.Heading, 0f);
					extraWasMoving[i] = true;
				}
				else if (extraWasMoving[i])
				{
					// Soltou o stick: para o ped em vez de continuar o ultimo TASK.
					extraPeds[i].Task.StandStill(1);
					extraWasMoving[i] = false;
				}

				// Botoes de acao (borda de subida)
				if (DIButtonPressed(st, prev, 0)) // A / cruz
					extraPeds[i].Task.Jump();
				if (DIButtonPressed(st, prev, 1)) // B / circulo
					ToggleExtraVehicle(i);
				if (DIButtonPressed(st, prev, 2) || DIButtonPressed(st, prev, 3)) // X / Y
					ShootExtra(i);
			}
			catch (Exception)
			{
				ReleaseExtraJoystick(i);
			}
		}
	}

	private static bool DIButtonPressed(JoystickState now, JoystickState prev, int index)
	{
		if (now == null || now.Buttons == null || index >= now.Buttons.Length) return false;
		bool cur = now.Buttons[index];
		bool old = prev != null && prev.Buttons != null && index < prev.Buttons.Length && prev.Buttons[index];
		return cur && !old;
	}

	private static float ApplyDIDeadzone(int value, float deadzone)
	{
		float v = (value - 32767.5f) / 32767.5f;
		if (Math.Abs(v) < deadzone / 32767.5f) return 0f;
		return v;
	}

	// Spawna P3 e P4 (chamado apos o P2 ser spawnado com sucesso)
	private void SpawnExtraPlayers()
	{
		for (int i = 0; i < numPlayers - 2; i++)
		{
			if (extraExists[i] && extraPeds[i] != null && extraPeds[i].Exists())
			{
				continue;
			}

			int model = 225514697; // Michael (Player_Zero)
			if (!TryLoadModel((uint)model, 8000))
			{
				UI.Notify("Falha ao carregar modelo para P" + (i + 3));
				continue;
			}

			Vector3 pos = ((Entity)Game.Player.Character).Position;
			pos.X += (i + 1) * 2.5f;
			pos.Y += (i + 1) * 1.5f;

			Ped ped = World.CreatePed(model, pos);
			if (ped == null || !ped.Exists())
			{
				UI.Notify("Falha ao criar P" + (i + 3));
				continue;
			}

			ped.BlockPermanentEvents = true;
			extraPeds[i] = ped;
			extraExists[i] = true;
			EnsureExtraBlip(i);
			SetupExtraPed(i);

			if (extraCamHandles[i] == 0)
			{
				extraCamHandles[i] = Function.Call<int>(unchecked((Hash)HASH_CREATE_CAM), "DEFAULT_SCRIPTED_CAMERA", true);
			}
			UI.Notify("~g~Jogador " + (i + 3) + " spawnado~s~");
		}

		activeCamHandle = (activeSecondaryIndex == -1) ? p2CamHandle : extraCamHandles[activeSecondaryIndex];
	}

	// Limpeza segura durante abort do script (sem chamadas nativas)
	private void ClearExtraPlayerState()
	{
		for (int i = 0; i < MAX_EXTRA; i++)
		{
			extraCamHandles[i] = 0;
			extraPeds[i] = null;
			extraExists[i] = false;
			ReleaseExtraJoystick(i);
			extraProductGuids[i] = Guid.Empty;
		}
		if (extraDirectInput != null)
		{
			try { extraDirectInput.Dispose(); } catch { }
			extraDirectInput = null;
		}
		extraControllersInitialized = false;
		activeSecondaryIndex = -1;
		activeCamHandle = 0;
	}

	// Remove todos os peds extras
	private void EnsureExtraBlip(int index)
	{
		if (!extraExists[index] || !((Entity)(object)extraPeds[index] != (Entity)null && ((Entity)extraPeds[index]).Exists()))
			return;
		try
		{
			if (extraBlips[index] == null || !extraBlips[index].Exists())
			{
				extraBlips[index] = ((Entity)extraPeds[index]).AddBlip();
				extraBlips[index].Sprite = (BlipSprite)1;
				extraBlips[index].Scale = 0.8f;
			}
			// Cores: P3 = verde, P4 = amarelo (P1 vermelho, P2 azul ja existem)
			if (index == 0)
				extraBlips[index].Color = (BlipColor)2;
			else
				extraBlips[index].Color = (BlipColor)5;
			extraBlips[index].Name = (index == 0) ? "Player 3" : "Player 4";
		}
		catch { }
	}

	private void SetupExtraPed(int index)
	{
		try
		{
			Ped ped = extraPeds[index];
			if (ped == null || !ped.Exists()) return;

			// Config base similar ao P2
			ped.BlockPermanentEvents = true;
			Function.Call((Hash)1616366714517706933L, ped, 400);
			Function.Call((Hash)7743618636000454307L, ped, 400);
			Function.Call((Hash)1807067481085428835L, ped, 3, false);
			Function.Call((Hash)1807067481085428835L, ped, 33, false);
			Function.Call((Hash)1807067481085428835L, ped, 48, true);
			Function.Call((Hash)1807067481085428835L, ped, 107, true);
			Function.Call((Hash)1807067481085428835L, ped, 146, false);
			Function.Call((Hash)1807067481085428835L, ped, 117, false);
			Function.Call((Hash)1807067481085428835L, ped, 157, true);
			Function.Call((Hash)1807067481085428835L, ped, 208, true);
			Function.Call((Hash)1807067481085428835L, ped, 226, true);
			Function.Call((Hash)1807067481085428835L, ped, 229, true);
			Function.Call(unchecked(unchecked((Hash)(-5948256542791926255L))), ped, true, true);
			Function.Call(unchecked(unchecked((Hash)(-1452570157180153684L))), ped, false);
			Function.Call((Hash)7011436265342456540L, ped, 1000f);
			Function.Call((Hash)2767847656522943876L, ped, 1, true);
			Function.Call((Hash)6604407477447426083L, ped, false);
			Function.Call((Hash)7173112365129895767L, ped, false);
			Function.Call((Hash)7756369285497873698L, ped, 50000);
			Function.Call((Hash)4884243307403809085L, ped, 500000);
			Function.Call((Hash)4350590797670664571L, ped, 2);
			Function.Call((Hash)5592521861259579479L, ped, 0);
			Function.Call((Hash)8858501697828937398L, ped, 100);
			Function.Call(unchecked(unchecked((Hash)(-1421300284113336712L))), ped, true);
			Function.Call((Hash)8116279360099375049L, ped, 0, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 60, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 58, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 27, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 26, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 8, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 5, false);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 46, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 27, true);
			Function.Call(unchecked(unchecked((Hash)(-6955927877681029095L))), ped, 17, false);

			// Armas basicas (igual P2)
			ped.Weapons.Give((WeaponHash)453432689, 250, true, true); // pistol
			Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), ped, 2725352035u, true);

			// Mesmo grupo/relacao do jogador para nao tretar com P1/P2
			int playerGroup = Game.Player.Character.RelationshipGroup;
			int pedGroup = ped.RelationshipGroup;
			Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 0, pedGroup, playerGroup);
			Function.Call(unchecked(unchecked((Hash)(-4673070063755315283L))), 0, playerGroup, pedGroup);
		}
		catch { }
	}

	private void UpdateExtraBlips()
	{
		// P1 (jogador principal) - seta vermelha
		try
		{
			Ped p1 = Game.Player.Character;
			if ((Entity)(object)p1 != (Entity)null && ((Entity)p1).Exists())
			{
				Blip b = ((Entity)p1).CurrentBlip;
				if (b == null || !b.Exists()) b = ((Entity)p1).AddBlip();
				b.Sprite = (BlipSprite)1;
				b.Color = (BlipColor)1; // vermelho
				b.Scale = 0.8f;
				b.Name = "Player 1";
			}
		}
		catch { }

		// P2 - seta azul
		try
		{
			if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists())
			{
				if (pedBlip == null || !pedBlip.Exists())
				{
					pedBlip = ((Entity)spawnedPed).AddBlip();
				}
				pedBlip.Sprite = (BlipSprite)1;
				pedBlip.Color = (BlipColor)3; // azul
				pedBlip.Scale = 0.8f;
				pedBlip.Name = "Player 2";
			}
		}
		catch { }

		// P3/P4
		for (int i = 0; i < MAX_EXTRA; i++)
		{
			EnsureExtraBlip(i);
		}
	}
	private void RemoveExtraPlayers()
	{
		for (int i = 0; i < MAX_EXTRA; i++)
		{
			if (extraCamHandles[i] != 0)
			{
				Function.Call(unchecked((Hash)HASH_SET_CAM_ACTIVE), extraCamHandles[i], false);
				Function.Call(unchecked((Hash)HASH_DESTROY_CAM), extraCamHandles[i], false);
				extraCamHandles[i] = 0;
			}
			if (extraPeds[i] != null && extraPeds[i].Exists())
			{
				extraPeds[i].Delete();
			}
			if (extraBlips[i] != null && extraBlips[i].Exists())
			{
				extraBlips[i].Remove();
			}
			extraBlips[i] = null;
			extraPeds[i] = null;
			extraExists[i] = false;
		}
		activeSecondaryIndex = -1;
		activeCamHandle = p2CamHandle;
	}

	// Atualiza movimento e camera dos jogadores extras (chamado todo frame)
	private void SyncExtraPedVitals(int index)
	{
		try
		{
			if (index < 0 || index >= MAX_EXTRA) return;
			Ped ped = extraPeds[index];
			if (ped == null || !ped.Exists() || ((Entity)ped).IsDead) return;
			Ped p1 = Game.Player.Character;
			if ((Entity)(object)p1 == (Entity)null || !((Entity)p1).Exists()) return;

			int targetMax = ((Entity)p1).MaxHealth;
			if (targetMax < 200) targetMax = 200;
			int targetHealth = ((Entity)p1).Health;
			if (targetHealth > targetMax) targetHealth = targetMax;

			Function.Call(unchecked(unchecked((Hash)(-7832642785894574868L))), ped, targetMax); // SET_PED_MAX_HEALTH
			if (((Entity)ped).MaxHealth != targetMax) ((Entity)ped).MaxHealth = targetMax;
			if (((Entity)ped).Health != targetHealth) ((Entity)ped).Health = targetHealth;

			int p1Armor = Function.Call<int>((Hash)1342689244433950830L, p1);
			int pedArmor = Function.Call<int>((Hash)1342689244433950830L, ped);
			if (pedArmor != p1Armor) Function.Call((Hash)2665473775085124645L, ped, p1Armor);
		}
		catch { }
	}

	private void HandleExtraAutoRespawns()
	{
		try
		{
			if (numPlayers <= 2) return;
			int now = Game.GameTime;
			Ped p1 = Game.Player.Character;
			for (int i = 0; i < numPlayers - 2; i++)
			{
				if (!extraExists[i] || extraPeds[i] == null || !extraPeds[i].Exists())
				{
					extraDeathTimes[i] = -1;
					extraArrestTimes[i] = -1;
					continue;
				}

				Ped ped = extraPeds[i];
				bool arrested = false;
				try { arrested = Function.Call<bool>((Hash)0xC136205F5C48DB04, ((Entity)ped).Handle); } catch { } // IS_PED_CUFFED
				if (!arrested)
				{
					try { arrested = Function.Call<bool>((Hash)0x90A09F3A45FED688, ((Entity)ped).Handle); } catch { } // IS_PED_BEING_ARRESTED
				}

				if (((Entity)ped).IsDead)
				{
					extraArrestTimes[i] = -1;
					if (extraDeathTimes[i] < 0)
					{
						extraDeathTimes[i] = now;
						UI.Notify("~r~P" + (i + 3) + " morreu~s~. Respawn em 10s...");
					}
					else if (now - extraDeathTimes[i] >= EXTRA_RESPAWN_DELAY_MS)
					{
						Vector3 respawnPos = ((Entity)ped).Position;
						if ((Entity)(object)p1 != (Entity)null && ((Entity)p1).Exists())
						{
							respawnPos = ((Entity)p1).Position + new Vector3((i + 1) * 1.5f, (i + 1) * 1.0f, 0f);
						}
						Function.Call((Hash)0x71BC8E838B9C6035, ((Entity)ped).Handle); // RESURRECT_PED
						((Entity)ped).Health = Math.Max(((Entity)ped).MaxHealth, 200);
						Function.Call((Hash)0x06843DA7060A026B, ((Entity)ped).Handle, respawnPos.X, respawnPos.Y, respawnPos.Z, false, false, false, true);
						Function.Call((Hash)0xAAA34F8A7CB32098, ((Entity)ped).Handle);
						SetupExtraPed(i);
						EnsureExtraBlip(i);
						extraDeathTimes[i] = -1;
						UI.Notify("~g~P" + (i + 3) + " respawnou");
					}
				}
				else if (arrested)
				{
					extraDeathTimes[i] = -1;
					if (extraArrestTimes[i] < 0)
					{
						extraArrestTimes[i] = now;
						UI.Notify("~y~P" + (i + 3) + " preso~s~. Respawn em 15s...");
					}
					else if (now - extraArrestTimes[i] >= EXTRA_ARREST_RESPAWN_DELAY_MS)
					{
						Vector3 respawnPos = ((Entity)ped).Position;
						if ((Entity)(object)p1 != (Entity)null && ((Entity)p1).Exists())
						{
							respawnPos = ((Entity)p1).Position + new Vector3((i + 1) * 1.5f, (i + 1) * 1.0f, 0f);
						}
						Function.Call((Hash)0xAAA34F8A7CB32098, ((Entity)ped).Handle);
						Function.Call((Hash)0x06843DA7060A026B, ((Entity)ped).Handle, respawnPos.X, respawnPos.Y, respawnPos.Z, false, false, false, true);
						try { ((Entity)ped).Health = Math.Max(((Entity)ped).MaxHealth, 200); } catch { }
						SetupExtraPed(i);
						EnsureExtraBlip(i);
						extraArrestTimes[i] = -1;
						UI.Notify("~g~P" + (i + 3) + " respawnou (prisao)");
					}
				}
				else
				{
					extraDeathTimes[i] = -1;
					extraArrestTimes[i] = -1;
				}
			}
		}
		catch { }
	}

	private void UpdateExtraPlayers()
	{
		if (numPlayers <= 2)
		{
			return;
		}

		for (int i = 0; i < numPlayers - 2; i++)
		{
			if (!extraExists[i] || extraPeds[i] == null || !extraPeds[i].Exists())
			{
				continue;
			}

			SyncExtraPedVitals(i);

			// O teclado (U/H/Y/J) pode controlar P1, P2 ou P3 conforme o menu.
			Ped inputPed = (i == 0 && keyboardTargetPlayer != 3)
				? GetCoopPed(keyboardTargetPlayer) : extraPeds[i];
			if (inputPed == null || !inputPed.Exists()) continue;

			float fx = 0f, fy = 0f;
			if (i == 0) // P3 (teclado)
			{
				if (p3Fwd) { fy += 1f; }
				if (p3Back) { fy -= 1f; }
				if (p3Left) { fx -= 1f; }
				if (p3Right) { fx += 1f; }
			}
			else // P4
			{
				if (p4Fwd) { fy += 1f; }
				if (p4Back) { fy -= 1f; }
				if (p4Left) { fx -= 1f; }
				if (p4Right) { fx += 1f; }
			}

			if (fx != 0f || fy != 0f)
			{
				Vector3 dir = inputPed.ForwardVector * fy + inputPed.RightVector * fx;
				Vector3 target = ((Entity)inputPed).Position + dir * 0.5f;
				Function.Call(unchecked((Hash)HASH_TASK_MOVE_TO_COORD),
					inputPed.Handle, target.X, target.Y, target.Z, 1f, -1,
					inputPed.Heading, 0f);
			}

			// Atualiza camera do jogador extra (sempre a acompanha)
			if (extraCamHandles[i] != 0 && Function.Call<bool>(unchecked((Hash)HASH_DOES_CAM_EXIST), extraCamHandles[i]))
			{
				Vector3 p = ((Entity)extraPeds[i]).Position;
				Vector3 look = p + extraPeds[i].ForwardVector * 5f + new Vector3(0f, 0f, 1f);
				Function.Call(unchecked((Hash)HASH_SET_CAM_COORDS), extraCamHandles[i], p.X, p.Y, p.Z + 1.2f);
				Function.Call(unchecked((Hash)HASH_POINT_CAM_AT_REAL), extraCamHandles[i], look.X, look.Y, look.Z);
			}
		}
	}

	// Conta quantos extras estao vivos
	private int CountLiveExtras()
	{
		int n = 0;
		for (int i = 0; i < numPlayers - 2; i++)
		{
			if (IsExtraPedAlive(i))
			{
				n++;
			}
		}
		return n;
	}

	// Cicla qual jogador secundario aparece na viewport 2 (pula inexistentes)
	private void CycleActiveView()
	{
		lastViewSwitch = DateTime.UtcNow;
		int live = CountLiveExtras();
		if (live == 0)
		{
			activeSecondaryIndex = -1;
			activeCamHandle = p2CamHandle;
			return;
		}

		int next = activeSecondaryIndex;
		for (int attempt = 0; attempt <= MAX_EXTRA; attempt++)
		{
			next++;
			if (next > MAX_EXTRA - 1)
			{
				next = -1; // volta para P2
			}
			if (next == -1 || IsExtraPedAlive(next))
			{
				break;
			}
		}

		int oldHandle = activeCamHandle;
		if (oldHandle != 0)
		{
			Function.Call(unchecked((Hash)HASH_SET_CAM_ACTIVE), oldHandle, false);
		}

		activeSecondaryIndex = next;
		activeCamHandle = (next == -1) ? p2CamHandle : extraCamHandles[next];

		if (activeCamHandle != 0)
		{
			Function.Call(unchecked((Hash)HASH_SET_CAM_ACTIVE), activeCamHandle, true);
		}
		UI.Notify("~b~Viewport 2: " + ((next == -1) ? "Jogador 2" : "Jogador " + (next + 3)) + "~s~");
	}

	private bool IsMenuOpen()
	{
		try
		{
			return menuPool != null && menuPool.IsAnyMenuOpen();
		}
		catch
		{
			return false;
		}
	}

	// Processa teclas pressionadas dos jogadores extras
	private void HandleExtraKeyDown(Keys key)
	{
		if (numPlayers <= 2 || IsMenuOpen())
		{
			return;
		}

		switch (key)
		{
			// P3 - U/H/Y/J (movimento) + I (pulo) / O (veiculo) / P (atirar)
			case Keys.U: p3Fwd = true; break;
			case Keys.H: p3Back = true; break;
			case Keys.Y: p3Left = true; break;
			case Keys.J: p3Right = true; break;
			case Keys.I: if (extraExists[0]) { extraPeds[0].Task.Jump(); } break;
			case Keys.O: if (extraExists[0]) { ToggleExtraVehicle(0); } break;
			case Keys.P: if (extraExists[0]) { ShootExtra(0); } break;

			// P4 - setas + Ctrl/Shift/Alt direitos
			case Keys.Up: p4Fwd = true; break;
			case Keys.Down: p4Back = true; break;
			case Keys.Left: p4Left = true; break;
			case Keys.Right: p4Right = true; break;
			case Keys.RControlKey: if (extraExists[1]) { extraPeds[1].Task.Jump(); } break;
			case Keys.RShiftKey: if (extraExists[1]) { ToggleExtraVehicle(1); } break;
			case Keys.Apps: if (extraExists[1]) { ShootExtra(1); } break;

			// F6 - troca manual de viewport
			case Keys.F6:
				if ((DateTime.UtcNow - lastViewSwitch).TotalMilliseconds >= VIEW_SWITCH_COOLDOWN_MS)
				{
					CycleActiveView();
				}
				break;
		}
	}

	// Processa teclas soltas dos jogadores extras
	private void HandleExtraKeyUp(Keys key)
	{
		if (numPlayers <= 2)
		{
			return;
		}
		switch (key)
		{
			case Keys.U: p3Fwd = false; break;
			case Keys.H: p3Back = false; break;
			case Keys.Y: p3Left = false; break;
			case Keys.J: p3Right = false; break;
			case Keys.Up: p4Fwd = false; break;
			case Keys.Down: p4Back = false; break;
			case Keys.Left: p4Left = false; break;
			case Keys.Right: p4Right = false; break;
		}
	}

	private bool IsExtraPedAlive(int index)
	{
		return index >= 0 && index < MAX_EXTRA
			&& extraExists[index] && extraPeds[index] != null
			&& extraPeds[index].Exists() && !((Entity)extraPeds[index]).IsDead;
	}


	private void EnsureExtraWeapon(Ped ped)
	{
		try
		{
			if (ped == null || !ped.Exists()) return;
			if (!ped.Weapons.HasWeapon((WeaponHash)453432689))
			{
				ped.Weapons.Give((WeaponHash)453432689, 250, true, true); // pistol
			}
			Function.Call(unchecked(unchecked((Hash)(-5911376166256149492L))), ped, 2725352035u, true); // unarmed
			Function.Call((Hash)5592521861259579479L, ped, 0);
			Function.Call(unchecked(unchecked((Hash)(-1421300284113336712L))), ped, true);
		}
		catch { }
	}

	private void ShootExtra(int index)
	{
		Ped ped = extraPeds[index];
		if (ped == null || !ped.Exists() || ((Entity)ped).IsDead) return;
		try
		{
			EnsureExtraWeapon(ped);
			WeaponHash current = (WeaponHash)Function.Call<int>((Hash)751455270629331523L, ped);
			bool unarmed = ((int)current == -1569615261 || (int)current == 0);

			// Se estiver desarmado, tenta ataque melee no ped mais proximo
			if (unarmed)
			{
				Ped targetMelee = GetNearestPedForExtra(ped, 10f);
				if (targetMelee != null && targetMelee.Exists() && !((Entity)targetMelee).IsDead)
				{
					Function.Call(unchecked(unchecked((Hash)(-1051902207227935612L))), ped, targetMelee, 0, 0);
					Function.Call((Hash)2048242048576781881L, ped, targetMelee, 0f, -1f, 0f, 0);
					return;
				}
			}

			// Se estiver em veiculo, atira para frente (drive-by simples)
			if (ped.IsInVehicle())
			{
				Vector3 dirV = ped.ForwardVector;
				Vector3 toV = ((Entity)ped).Position + dirV * 45f + new Vector3(0f, 0f, 0.3f);
				Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), ped, true);
				Function.Call((Hash)637987121588266866L, ((Entity)ped).Handle, 0, 0, toV.X, toV.Y, toV.Z, true);
				ped.Task.ShootAt(toV, 800);
				return;
			}

			// A pe: tenta atirar no ped inimigo/proximo mais perto; se nao houver, atira para frente
			Ped target = GetNearestPedForExtra(ped, 60f);
			if (target != null && target.Exists() && !((Entity)target).IsDead)
			{
				Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), ped, true);
				Function.Call((Hash)637987121588266866L, ((Entity)ped).Handle, ((Entity)target).Handle, 1200, 3607063905u);
				return;
			}

			Vector3 dir = ped.ForwardVector;
			Vector3 to = ((Entity)ped).Position + dir * 35f + new Vector3(0f, 0f, 0.5f);
			Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), ped, true);
			Function.Call((Hash)637987121588266866L, ((Entity)ped).Handle, 0, 0, to.X, to.Y, to.Z, true);
			ped.Task.ShootAt(to, 800);
		}
		catch
		{
			try
			{
				Vector3 dir = ped.ForwardVector;
				ped.Task.ShootAt(((Entity)ped).Position + dir * 30f + new Vector3(0f, 0f, 1f), 1000);
			}
			catch { }
		}
	}

	private Ped GetNearestPedForExtra(Ped source, float maxDist)
	{
		try
		{
			Ped[] all = World.GetAllPeds();
			Ped best = null;
			float bestDist = maxDist;
			foreach (Ped p in all)
			{
				if (p == null || !p.Exists() || ((Entity)p).IsDead) continue;
				if (((Entity)p).Handle == ((Entity)source).Handle) continue;
				if (((Entity)p).Handle == ((Entity)Game.Player.Character).Handle) continue;
				if ((Entity)(object)spawnedPed != (Entity)null && ((Entity)spawnedPed).Exists() && ((Entity)p).Handle == ((Entity)spawnedPed).Handle) continue;
				bool isExtra = false;
				for (int j = 0; j < MAX_EXTRA; j++)
				{
					if (extraPeds[j] != null && extraPeds[j].Exists() && ((Entity)p).Handle == ((Entity)extraPeds[j]).Handle) { isExtra = true; break; }
				}
				if (isExtra) continue;
				float d = Vector3.Distance(((Entity)source).Position, ((Entity)p).Position);
				if (d < bestDist) { bestDist = d; best = p; }
			}
			return best;
		}
		catch { return null; }
	}

	private void ToggleExtraVehicle(int index)
	{
		Ped ped = extraPeds[index];
		if (ped == null || !ped.Exists() || ((Entity)ped).IsDead) return;
		try
		{
			if (ped.IsInVehicle())
			{
				Vehicle currentVehicle = ped.CurrentVehicle;
				if ((Entity)(object)currentVehicle != (Entity)null)
				{
					Function.Call((Hash)4803349002010823870L, currentVehicle, 0f);
					Function.Call(unchecked(unchecked((Hash)(-2166446847354211635L))), ped);
					Script.Wait(0);
					if (currentVehicle.Speed < 7f)
						Function.Call(unchecked(unchecked((Hash)(-3180721793039024638L))), ped, currentVehicle, 0);
					else
						Function.Call(unchecked(unchecked((Hash)(-3180721793039024638L))), ped, currentVehicle, 4160);
				}
				else
				{
					ped.Task.LeaveVehicle();
				}
				return;
			}

			Vehicle nearest = World.GetClosestVehicle(((Entity)ped).Position, 6f);
			if (nearest == null || !nearest.Exists()) return;

			VehicleSeat seat = FindFreeSeatForExtra(nearest);
			if ((int)seat == -3) return;

			Ped seatPed = nearest.GetPedOnSeat(seat);
			if ((Entity)(object)seatPed != (Entity)null && ((Entity)seatPed).Exists() && ((Entity)seatPed).IsDead)
			{
				Function.Call(unchecked(unchecked((Hash)(-6150985209841770344L))), seatPed);
			}

			int seatIndex = VehicleSeatToNativeIndexForExtra(seat);
			Function.Call(unchecked(unchecked((Hash)(-7557822519936548113L))), ped, true);
			Function.Call(unchecked(unchecked((Hash)(-4463541488414843736L))), ((Entity)ped).Handle, ((Entity)nearest).Handle, 10000, seatIndex, 1f, 8, 0);
		}
		catch
		{
			try
			{
				Vehicle v = World.GetClosestVehicle(((Entity)ped).Position, 6f);
				if (v != null && v.Exists() && !ped.IsInVehicle()) ped.Task.WarpIntoVehicle(v, unchecked((VehicleSeat)(-2)));
			}
			catch { }
		}
	}

	private VehicleSeat FindFreeSeatForExtra(Vehicle vehicle)
	{
		VehicleSeat[] seats = new VehicleSeat[]
		{
			(VehicleSeat)0, (VehicleSeat)1, (VehicleSeat)2, (VehicleSeat)(-1)
		};
		foreach (VehicleSeat s in seats)
		{
			if (vehicle.IsSeatFree(s)) return s;
		}
		Ped d = vehicle.GetPedOnSeat((VehicleSeat)(-1));
		if ((Entity)(object)d != (Entity)null && ((Entity)d).Exists() && ((Entity)d).IsDead) return (VehicleSeat)(-1);
		return (VehicleSeat)(-3);
	}

	private int VehicleSeatToNativeIndexForExtra(VehicleSeat seat)
	{
		return ((int)seat - -1) switch
		{
			0 => -1,
			1 => 0,
			2 => 1,
			3 => 2,
			_ => -1,
		};
	}
}
