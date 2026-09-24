using System;

// Camada de Comunicação: contrato entre a Lógica de Jogo e a fonte de esferas físicas
// (ou simulada, enquanto o hardware não existe/não está conectado).
//
// A detecção é por chaminé — cada uma tem seu próprio sensor físico e dispara o barril
// correspondente. Já a liberação é uma ação única e compartilhada: quando um barril sai
// da tela (BarrelExitZone.OnBarrelExited), libera-se uma esfera pendente, não importa de
// qual chaminé ela veio nem qual barril foi. Por isso os dois lados (detecção/liberação)
// não são simétricos nesta interface.
public interface IBallCommunication
{
    // Esfera inserida na chaminé normal -> o Spawner deve criar um barril comum.
    event Action OnNormalBallDetected;

    // Esfera inserida na chaminé da fornalha -> o FireballSpawner deve criar barril + foguinho.
    event Action OnFireballBallDetected;

    // Um barril saiu da tela -> libera uma esfera física pendente (qualquer uma).
    void SendReleaseBall();
}
