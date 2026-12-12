using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Coordena a transição entre a Fase 1 (Órbita Principal, 5 linhas) e a
/// Fase 2 (Ponte Orbital, 3 linhas), o clarão na travessia e a atmosfera espacial própria.
/// </summary>
public sealed class QuasarPhaseController : MonoBehaviour
{
    public const int FaixasFasePrincipal = 5;
    public const int FaixasFendaQuasar = 3;

    public PlayerController jogador;
    public FloorGenerator chao;
    public ObstacleSpawner obstaculos;
    public CampoDeAsteroides asteroides;
    public MeteorChallenge desafioMeteoros;
    public BlackHoleBackdrop cenarioBuracoNegro;

    static readonly Color GrafiteArco = new Color(0.085f, 0.085f, 0.095f);
    static readonly Color NevoaQuasar = new Color(0.002f, 0.002f, 0.003f);

    bool emFenda;
    float misturaClima;
    float realceDiscoOriginal;
    float exposicaoFundoOriginal = 1f;

    enum EstadoGiro { Normal, Puxando, DeLado, Voltando }
    EstadoGiro estadoGiro;
    float proximoGiro = 10f;
    float relogioGiro;
    float direcaoGiro = 1f;
    float giroAtual;
    const float AnguloGiroLateral = 90f;
    const float DuracaoPuxao = 1.5f;
    const float DuracaoDeLado = 8.5f;
    const float DuracaoRetorno = 1.6f;

    CanvasGroup grupoClarao;
    Image imagemClarao;
    float tempoClarao = -1f;
    const float DuracaoClarao = 0.48f;

    void Start()
    {
        if (cenarioBuracoNegro != null)
        {
            realceDiscoOriginal = cenarioBuracoNegro.realceDoDisco;
            exposicaoFundoOriginal = cenarioBuracoNegro.exposicaoDoFundo;
        }
        CriarClaraoDimensional();
        if (GameManager.Instancia != null && GameManager.Instancia.comecarNaFase2)
            GameManager.Instancia.IniciarDiretoNaFase2();
    }

    public void AplicarFase(bool ativarFendaQuasar, bool comEfeitoTransicao = true)
    {
        emFenda = ativarFendaQuasar;
        int novasFaixas = emFenda ? FaixasFendaQuasar : FaixasFasePrincipal;

        if (jogador != null) jogador.DefinirQuantidadeFaixas(novasFaixas);
        if (chao != null) chao.DefinirFase(novasFaixas, emFenda);
        if (asteroides != null && jogador != null)
            asteroides.DefinirMeiaLarguraPista(novasFaixas * jogador.larguraFaixa / 2f);
        if (obstaculos != null) obstaculos.ReconfigurarParaFase();
        if (desafioMeteoros != null) desafioMeteoros.AjustarFaixas();

        if (!emFenda)
        {
            estadoGiro = EstadoGiro.Normal;
            giroAtual = 0f;
            CameraFollow.DefinirGiroLateral(0f, 0f);
        }
        else
        {
            estadoGiro = EstadoGiro.Normal;
            proximoGiro = (GameManager.Instancia != null ? GameManager.Instancia.TempoDeJogo : 0f) + 10f;
        }

        if (comEfeitoTransicao)
        {
            DispararClarao(emFenda ? new Color(0.28f, 0.30f, 0.34f) : EstiloUI.Ciano);
            CameraFollow.Tremer(0.28f, 0.20f);
        }
    }

    void Update()
    {
        GameManager jogo = GameManager.Instancia;
        float alvoClima = emFenda && (jogo == null || jogo.Estado != EstadoJogo.FimDeJogo) ? 1f : 0f;
        misturaClima = Mathf.MoveTowards(misturaClima, alvoClima, Time.deltaTime * 2.2f);
        RenderSettings.fogColor = Color.Lerp(Color.black, NevoaQuasar, misturaClima);
        if (cenarioBuracoNegro != null)
        {
            cenarioBuracoNegro.realceDoDisco = Mathf.Lerp(realceDiscoOriginal, Mathf.Max(realceDiscoOriginal, 0.35f), misturaClima);
            cenarioBuracoNegro.exposicaoDoFundo = Mathf.Lerp(exposicaoFundoOriginal, Mathf.Max(exposicaoFundoOriginal, 1.18f), misturaClima);
        }

        AtualizarGiroGravitacional(jogo);
        AtualizarClarao();
    }

    void AtualizarGiroGravitacional(GameManager jogo)
    {
        if (!emFenda || jogo == null || jogo.Estado != EstadoJogo.Jogando)
        {
            if (jogo != null && jogo.Estado == EstadoJogo.Pausado) return;
            if (Mathf.Abs(giroAtual) > 0.01f)
            {
                giroAtual = Mathf.MoveTowards(giroAtual, 0f, Time.deltaTime * 80f);
                CameraFollow.DefinirGiroLateral(giroAtual, 0f);
            }
            return;
        }

        float dt = Time.deltaTime;
        float fovExtra = 0f;
        switch (estadoGiro)
        {
            case EstadoGiro.Normal:
                giroAtual = 0f;
                if (jogo.TempoDeJogo >= proximoGiro)
                {
                    estadoGiro = EstadoGiro.Puxando;
                    relogioGiro = 0f;
                    direcaoGiro = Random.value < 0.5f ? -1f : 1f;
                    jogo.SomGravitacional();
                    CameraFollow.Tremer(0.45f, 0.22f);
                    GameplayHud.Avisar("PUXÃO GRAVITACIONAL!", "a gravidade está virando a pista de lado",
                        new Color(1f, 0.62f, 0.20f), 2.4f);
                }
                break;

            case EstadoGiro.Puxando:
                relogioGiro += dt;
                float tPuxao = Mathf.Clamp01(relogioGiro / DuracaoPuxao);
                giroAtual = direcaoGiro * AnguloGiroLateral * Mathf.SmoothStep(0f, 1f, tPuxao);
                fovExtra = Mathf.Sin(tPuxao * Mathf.PI) * 4.5f;
                if (tPuxao >= 1f)
                {
                    estadoGiro = EstadoGiro.DeLado;
                    relogioGiro = 0f;
                }
                break;

            case EstadoGiro.DeLado:
                relogioGiro += dt;
                // Oscilação sutil enquanto a pista permanece virada de lado pela gravidade.
                giroAtual = direcaoGiro * AnguloGiroLateral + Mathf.Sin(relogioGiro * 2.1f) * 1.4f;
                fovExtra = 2.5f;
                if (relogioGiro >= DuracaoDeLado)
                {
                    estadoGiro = EstadoGiro.Voltando;
                    relogioGiro = 0f;
                    int bonus = jogo.BonusGravitacional(120);
                    GameplayHud.Avisar("GRAVIDADE ESTABILIZADA", "+" + bonus + " pontos",
                        new Color(0.32f, 0.82f, 1f), 1.9f);
                }
                break;

            case EstadoGiro.Voltando:
                relogioGiro += dt;
                float tVolta = Mathf.Clamp01(relogioGiro / DuracaoRetorno);
                giroAtual = direcaoGiro * AnguloGiroLateral * (1f - Mathf.SmoothStep(0f, 1f, tVolta));
                fovExtra = (1f - tVolta) * 2.5f;
                if (tVolta >= 1f)
                {
                    giroAtual = 0f;
                    estadoGiro = EstadoGiro.Normal;
                    proximoGiro = jogo.TempoDeJogo + Random.Range(18f, 26f);
                }
                break;
        }

        CameraFollow.DefinirGiroLateral(giroAtual, fovExtra);
    }

    void CriarClaraoDimensional()
    {
        var obj = new GameObject("ClaraoDimensionalQuasar", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        obj.transform.SetParent(transform, false);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;
        grupoClarao = obj.GetComponent<CanvasGroup>();
        grupoClarao.interactable = grupoClarao.blocksRaycasts = false;
        grupoClarao.alpha = 0f;

        var tela = new GameObject("Luz", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        tela.SetParent(obj.transform, false);
        tela.anchorMin = Vector2.zero;
        tela.anchorMax = Vector2.one;
        tela.offsetMin = tela.offsetMax = Vector2.zero;
        imagemClarao = tela.GetComponent<Image>();
        imagemClarao.raycastTarget = false;
        imagemClarao.color = GrafiteArco;
        obj.SetActive(false);
    }

    void DispararClarao(Color cor)
    {
        if (grupoClarao == null || imagemClarao == null) return;
        imagemClarao.color = Color.Lerp(cor, Color.white, 0.35f);
        tempoClarao = 0f;
        grupoClarao.alpha = 0.42f;
        grupoClarao.gameObject.SetActive(true);
    }

    void AtualizarClarao()
    {
        if (tempoClarao < 0f || grupoClarao == null) return;
        tempoClarao += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(tempoClarao / DuracaoClarao);
        grupoClarao.alpha = 0.42f * (1f - Mathf.SmoothStep(0f, 1f, t));
        if (t >= 1f)
        {
            tempoClarao = -1f;
            grupoClarao.alpha = 0f;
            grupoClarao.gameObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        RenderSettings.fogColor = Color.black;
        CameraFollow.DefinirGiroLateral(0f, 0f);
    }
}
