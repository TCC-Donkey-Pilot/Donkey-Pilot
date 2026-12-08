using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Camada de Entrada compartilhada: junta o teclado (Input Manager antigo, eixos
// "Horizontal"/"Vertical"/"Jump") com o controle do gabinete arcade (placa Raspberry Pi
// Pico RP2040, que o Windows enxerga como um controle USB comum).
//
// O controle é lido pelo Input System novo porque o manche de 8 direções do arcade chega
// como hat/D-pad, que o Input Manager antigo não lê de forma confiável. Os dois funcionam
// ao mesmo tempo: em cada eixo vale quem estiver mais inclinado (teclado ou manche), e o
// botão é "apertou um OU outro".
//
// O gabinete só tem o manche e um botão, então qualquer botão do controle conta como
// pulo/confirmar. Esc (voltar) e R (reiniciar) continuam só no teclado; no arcade dá pra
// fazer tudo pelos menus com manche + botão.
public static class GameInput
{
    // Abaixo disso o manche é considerado parado (evita andar sozinho com folga mecânica
    // ou ruído de um analógico de verdade).
    private const float StickDeadZone = 0.3f;

    private static int cachedFrame = -1;
    private static float controllerHorizontal;
    private static float controllerVertical;
    private static bool controllerButtonPressed;

    // Eixo do controle sozinho (-1..1), já com zona morta.
    public static float ControllerHorizontal { get { Refresh(); return controllerHorizontal; } }
    public static float ControllerVertical { get { Refresh(); return controllerVertical; } }

    // Algum botão do controle foi apertado neste frame.
    public static bool ControllerButtonPressed { get { Refresh(); return controllerButtonPressed; } }

    // Eixo combinado (teclado + controle). raw = true usa GetAxisRaw (menus); false usa
    // GetAxis com a suavização do Input Manager (movimento do jogador).
    public static float GetAxis(string legacyAxis, bool raw = false, bool includeController = true)
    {
        float keyboard = raw ? Input.GetAxisRaw(legacyAxis) : Input.GetAxis(legacyAxis);
        if (!includeController)
        {
            return keyboard;
        }

        float controller = legacyAxis == "Vertical" ? ControllerVertical : ControllerHorizontal;
        return Mathf.Abs(controller) > Mathf.Abs(keyboard) ? controller : keyboard;
    }

    // Pulo/confirmar: botão do Input Manager (espaço) ou qualquer botão do controle.
    public static bool GetJumpDown(string legacyButton = "Jump", bool includeController = true)
    {
        return Input.GetButtonDown(legacyButton) || (includeController && ControllerButtonPressed);
    }

    // Lê todos os controles conectados uma vez por frame, mesmo que vários scripts
    // perguntem no mesmo frame.
    private static void Refresh()
    {
        if (cachedFrame == Time.frameCount)
        {
            return;
        }
        cachedFrame = Time.frameCount;

        controllerHorizontal = 0f;
        controllerVertical = 0f;
        controllerButtonPressed = false;

        foreach (Gamepad gamepad in Gamepad.all)
        {
            Accumulate(gamepad.leftStick);
            Accumulate(gamepad.dpad);
            CheckButtons(gamepad);
        }

        foreach (Joystick joystick in Joystick.all)
        {
            Accumulate(joystick.stick);
            Accumulate(joystick.hatswitch);
            CheckButtons(joystick);
        }
    }

    // Vector2Control cobre o leftStick do Gamepad (StickControl) e o stick do Joystick.
    private static void Accumulate(Vector2Control stick)
    {
        if (stick == null)
        {
            return;
        }
        Combine(stick.x.ReadValue(), stick.y.ReadValue());
    }

    // D-pad/hat lido botão a botão: assim a diagonal vale 1 em cada eixo (o valor padrão
    // do Input System normaliza a diagonal pra ~0.7).
    private static void Accumulate(DpadControl dpad)
    {
        if (dpad == null)
        {
            return;
        }
        float x = (dpad.right.isPressed ? 1f : 0f) - (dpad.left.isPressed ? 1f : 0f);
        float y = (dpad.up.isPressed ? 1f : 0f) - (dpad.down.isPressed ? 1f : 0f);
        Combine(x, y);
    }

    private static void Combine(float x, float y)
    {
        if (Mathf.Abs(x) >= StickDeadZone && Mathf.Abs(x) > Mathf.Abs(controllerHorizontal))
        {
            controllerHorizontal = Mathf.Clamp(x, -1f, 1f);
        }
        if (Mathf.Abs(y) >= StickDeadZone && Mathf.Abs(y) > Mathf.Abs(controllerVertical))
        {
            controllerVertical = Mathf.Clamp(y, -1f, 1f);
        }
    }

    // Só botões "de verdade" ligados direto no aparelho. Ficam de fora as direções do
    // manche/D-pad, que o Input System também expõe como botões (filhos do stick/dpad).
    private static void CheckButtons(InputDevice device)
    {
        if (controllerButtonPressed)
        {
            return;
        }

        foreach (InputControl control in device.allControls)
        {
            if (control is ButtonControl button &&
                control.parent == device &&
                !control.synthetic &&
                button.wasPressedThisFrame)
            {
                controllerButtonPressed = true;
                return;
            }
        }
    }

    // Avisa no Console qual controle foi reconhecido, pra conferir no gabinete se o Unity
    // está enxergando o arcade (uma linha por controle, só ao iniciar e ao conectar).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void LogConnectedControllers()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        InputSystem.onDeviceChange += OnDeviceChange;

        foreach (InputDevice device in InputSystem.devices)
        {
            if (device is Gamepad || device is Joystick)
            {
                Debug.Log($"[GameInput] Controle reconhecido: {device.displayName} ({device.layout}).");
            }
        }
    }

    private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (!(device is Gamepad || device is Joystick))
        {
            return;
        }

        if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
        {
            Debug.Log($"[GameInput] Controle conectado: {device.displayName} ({device.layout}).");
        }
        else if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected)
        {
            Debug.LogWarning($"[GameInput] Controle desconectado: {device.displayName}.");
        }
    }
}
