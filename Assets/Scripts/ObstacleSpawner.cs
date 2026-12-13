using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cria obstáculos e moedas na frente do jogador, apaga o que ficou
/// para trás e verifica as colisões com o cubo.
///
/// Tipos de obstáculo:
///  - Pirâmide: pule por cima ou desvie.
///  - Barreira suspensa: deslize por baixo ou desvie.
///  - Parede de cor:    barreira luminosa; só atravessa com o cubo da mesma cor.
///  - Projétil:         disparado pelas naves inimigas (ver Enemy).
/// Sempre existe um caminho possível em cada fileira.
/// </summary>
[DefaultExecutionOrder(100)]
public class ObstacleSpawner : MonoBehaviour
{
    public PlayerController jogador;

    [Header("Geração")]
    [Tooltip("Até que distância à frente os objetos são criados.")]
    public float distanciaVisao = 130f;
    [Tooltip("Trecho livre no começo da partida.")]
    public float inicioLivre = 45f;
    [Tooltip("Tempo (s) entre fileiras no começo e na dificuldade máxima.")]
    public float tempoReacaoInicial = 1.5f;
    public float tempoReacaoFinal = 0.95f;

    [Header("Moedas")]
    [Range(0f, 1f)] public float chanceMoedas = 0.65f;

    [Header("Fenômenos gravitacionais")]
    [Tooltip("Segundos de jogo até poder aparecer um mini buraco negro.")]
    public float inicioBuracos = 45f;
    [Range(0f, 1f)] public float chanceBuraco = 0.2f;
    [Tooltip("Segundos de jogo até o primeiro estilingue gravitacional.")]
    public float inicioEstilingue = 20f;

    [Header("Paredes de cor")]
    [Tooltip("Chance de uma fileira ser uma parede de cor.")]
    [Range(0f, 1f)] public float chanceParedeDeCor = 0.14f;

    [Header("Inimigos")]
    [Tooltip("Segundos de jogo até o primeiro inimigo aparecer.")]
    public float primeiroInimigo = 15f;
    [Tooltip("Intervalo (s) entre o surgimento de um inimigo e o do próximo.")]
    public float intervaloInimigoMin = 16f;
    public float intervaloInimigoMax = 26f;
    [Tooltip("Velocidade do projétil vindo contra o jogador.")]
    public float velocidadeProjetil = 8f;

    Enemy inimigoAtual;
    int inimigosCriados;
    float proximoInimigo;
    float zInicial;

    [System.Flags]
    enum Obst { Nenhum = 0, Baixo = 1, Barra = 2 }

    readonly List<TrackItem> itens = new List<TrackItem>();
    float proximoZ;
    float proximoEstilingueZ;
    float proximoBuracoZ;
    bool curvaturaRemovida;
    EstadoJogo estadoAnterior = EstadoJogo.Menu;
    Bounds caixaAnterior;
    int passoPadrao;
    int faixaRota;
    bool comecaComPulo;
    bool emChuvaDeMeteoros;
    int faixaSeguraDaChuva;
    float proximaFileiraDeMoedasDaChuva;

    int Faixas => jogador.quantidadeFaixas;
    float MeiaPista => Faixas * jogador.larguraFaixa / 2f;

    [Header("Power-ups solares")]
    const float IntervaloNormal = 25f;
    const float EsperaNaChuva = 45f;
    const float EsperaAposChuva = 60f;
    public float alcanceIma = 7f;
    float proximoPowerUpEm = IntervaloNormal;
    int indicePowerUp;
    bool portalFase2Criado;
    float zPortalFase2 = float.PositiveInfinity;
    TrackItem itemPortalFase2;
    void CriarPowerUp(int faixa, float z)
    {
        PoderSolar poder = (PoderSolar)(indicePowerUp++ % 3);
        var obj = SolarPowerUps.CriarColetavel(transform, new Vector3(jogador.PosicaoXDaFaixa(faixa), 0.65f, z), poder);
        var item = Registrar(obj, TipoItem.PowerUp, Vector3.one * 1.05f);
        item.poder = poder;
    }
    void CriarPontoDeTransicao(float z)
    {
        float larguraTotal = Faixas * jogador.larguraFaixa;
        float bordaX = larguraTotal * 0.5f + 0.35f;
        var raiz = new GameObject("PontoDeTransicaoFase2");
        raiz.transform.SetParent(transform, false);
        raiz.transform.position = new Vector3(0f, 0f, z);

        Color preto = new Color(0.015f, 0.015f, 0.020f);
        Color grafite = new Color(0.28f, 0.30f, 0.34f);
        Material matPreto = Visual.MatMetal(preto, 0.45f);

        for (int lado = -1; lado <= 1; lado += 2)
        {
            Visual.Forma(PrimitiveType.Cube, "PilarTransicao", raiz.transform,
                new Vector3(lado * bordaX, 2.1f, 0f), new Vector3(0.42f, 4.2f, 0.55f), preto, raio: 0.04f)
                .GetComponent<Renderer>().sharedMaterial = matPreto;
            Visual.Forma(PrimitiveType.Cube, "FrisoPilar", raiz.transform,
                new Vector3(lado * (bordaX - 0.22f), 2.1f, -0.25f), new Vector3(0.06f, 3.8f, 0.06f), grafite, true, raio: 0f);
        }

        Visual.Forma(PrimitiveType.Cube, "ArcoSuperior", raiz.transform,
            new Vector3(0f, 4.15f, 0f), new Vector3(larguraTotal + 1.1f, 0.36f, 0.52f), preto, raio: 0.04f)
            .GetComponent<Renderer>().sharedMaterial = matPreto;
        Visual.Forma(PrimitiveType.Cube, "FaixaNoPiso", raiz.transform,
            new Vector3(0f, 0.025f, 0f), new Vector3(larguraTotal, 0.03f, 0.75f), grafite, true, raio: 0f);

        raiz.AddComponent<CurvaturaDaMalha>();
        itemPortalFase2 = Registrar(raiz, TipoItem.Estilingue, Vector3.zero);
    }
    void Start()
    {
        float z = jogador.transform.position.z;
        zInicial = z;
        faixaRota = Faixas / 2;
        caixaAnterior = jogador.Limites;
        proximoInimigo = primeiroInimigo;
        proximoZ = z + inicioLivre;
        proximoEstilingueZ = z + Random.Range(220f, 320f);
        proximoBuracoZ = z;
    }

    void Update()
    {
        GameManager jogo = GameManager.Instancia;
        if (jogo == null || jogador == null || jogo.EmResultado) return;

        bool vinhaJogando = estadoAnterior == EstadoJogo.Jogando;
        bool retomando = estadoAnterior == EstadoJogo.Pausado && jogo.Estado == EstadoJogo.Jogando;
        estadoAnterior = jogo.Estado;
        if (retomando)
        {
            for (int i = 0; i < itens.Count; i++)
                if (itens[i] != null) PolyhedronVisual.RestaurarCorpo(itens[i].gameObject);
        }
        // A pausa não gera, remove nem move obstáculos; o primeiro quadro sem
        // deltaTime também aguarda antes de atualizar colisões e projéteis.
        if (jogo.Estado == EstadoJogo.Pausado || (jogo.Estado == EstadoJogo.Jogando && Time.deltaTime <= 0f)) return;
        // Desfaz a curvatura do quadro anterior: a lógica e as colisões usam a posição real.
        RestaurarCurvatura();
        float zJogador = jogador.transform.position.z;

        if (!jogo.EmFendaQuasar && !portalFase2Criado && jogo.Estado == EstadoJogo.Jogando &&
            jogo.Pontos >= GameManager.PontosParaFase2)
        {
            portalFase2Criado = true;
            zPortalFase2 = Mathf.Max(proximoZ + 8f, zJogador + 72f);
            CriarPontoDeTransicao(zPortalFase2);
            proximoZ = zPortalFase2 + 18f;
            GameplayHud.Avisar("PONTO DE TRANSIÇÃO À FRENTE", "atravesse o portal para a Fase 2 (3 linhas)",
                new Color(0.76f, 0.78f, 0.84f), 2.4f);
        }

        if (jogo.Estado == EstadoJogo.Jogando && !jogo.EmFendaQuasar && portalFase2Criado && zJogador >= zPortalFase2)
        {
            zPortalFase2 = float.PositiveInfinity;
            jogo.EntrarNaFase2();
            return;
        }

        if (emChuvaDeMeteoros)
        {
            float horizonte = zJogador + Mathf.Min(distanciaVisao, jogo.Velocidade * 2.6f + 8f);
            if (jogo.TempoDeJogo >= proximoPowerUpEm)
            {
                CriarPowerUp(Random.Range(0, Faixas), horizonte);
                proximoPowerUpEm = jogo.TempoDeJogo + EsperaNaChuva;
            }
            while (proximaFileiraDeMoedasDaChuva < horizonte)
            {
                if (Random.value < chanceMoedas)
                    CriarMoedas(faixaSeguraDaChuva, proximaFileiraDeMoedasDaChuva, Obst.Nenhum, jogo.Velocidade);
                proximaFileiraDeMoedasDaChuva += Mathf.Max(16f, jogo.Velocidade * 1.25f);
            }
        }
        else
        {
            while (proximoZ < zJogador + distanciaVisao)
                proximoZ += CriarFileira(proximoZ, jogo);
        }

        // De tempos em tempos chega uma nave inimiga (uma de cada vez).
        if (!emChuvaDeMeteoros && jogo.Estado == EstadoJogo.Jogando && inimigoAtual == null &&
            jogo.TempoDeJogo >= proximoInimigo)
        {
            // O primeiro é sempre o Atirador (mais simples); depois, qualquer tipo.
            TipoInimigo tipo = inimigosCriados == 0
                ? TipoInimigo.Atirador
                : (TipoInimigo)Random.Range(0, 4);
            inimigosCriados++;

            inimigoAtual = new GameObject("Inimigo" + tipo).AddComponent<Enemy>();
            inimigoAtual.Configurar(jogador, this, tipo);
            proximoInimigo = jogo.TempoDeJogo + Random.Range(intervaloInimigoMin, intervaloInimigoMax);
        }

        Bounds caixa = jogador.Limites;
        AtualizarItens(jogo, zJogador, vinhaJogando ? caixaAnterior : caixa, caixa);
        caixaAnterior = caixa;
    }

    // ---------- Atualização e colisão ----------

    void AtualizarItens(GameManager jogo, float zJogador, Bounds anterior, Bounds caixaJogador)
    {
        bool jogando = jogo.Estado == EstadoJogo.Jogando;

        for (int i = itens.Count - 1; i >= 0; i--)
        {
            TrackItem item = itens[i];
            if (item == null) { itens.RemoveAt(i); continue; }

            Transform t = item.transform;
            Vector3 posicaoAnteriorDoItem = t.position;

            // Ficou para trás: apaga.
            if (t.position.z < Mathf.Min(zJogador, anterior.center.z) - 15f)
            {
                Remover(i);
                continue;
            }

            if (item.girar) t.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World);

            if (!jogando) continue;

            // O ímã respeita a cor da moeda; não cria coleta dupla nem dano involuntário.
            if (item.tipo == TipoItem.Moeda && item.corId == jogador.CorId && jogo.RestantePoder(PoderSolar.Ima) > 0 &&
                Vector3.Distance(t.position, caixaJogador.center) <= alcanceIma)
                t.position = Vector3.MoveTowards(t.position, caixaJogador.center, (jogo.Velocidade + 20f) * Time.deltaTime);

            // Estilingue gravitacional: avalia a passagem quando o Sol chega ao lado do asteroide.
            if (item.tipo == TipoItem.Estilingue)
            {
                if (item == itemPortalFase2) continue;
                if (!item.atravessado && t.position.z <= zJogador)
                {
                    item.atravessado = true;
                    AvaliarEstilingue(item, jogo);
                }
                continue;
            }

            // Obstáculo móvel: vai e volta entre as bordas da pista.
            if (item.velocidadeX != 0f)
            {
                Vector3 p = t.position;
                p.x += item.velocidadeX * Time.deltaTime;
                float limite = MeiaPista - item.tamanho.x / 2f;
                if (Mathf.Abs(p.x) > limite)
                {
                    p.x = Mathf.Sign(p.x) * limite;
                    item.velocidadeX = -item.velocidadeX;
                }
                t.position = p;
            }

            // Projétil: desce até a altura do cubo e voa contra o jogador.
            // Se bater em um obstáculo no caminho, some (dá para se proteger atrás deles).
            if (item.projetil)
            {
                Vector3 p = t.position;
                p.z += item.velocidadeZ * Time.deltaTime;
                p.y = Mathf.MoveTowards(p.y, item.alturaVoo, 10f * Time.deltaTime);

                float limiteX = MeiaPista - 0.5f;

                // Onda: balança em torno da faixa em que foi lançado.
                if (item.ondaAmplitude > 0f)
                {
                    item.fase += item.ondaFrequencia * Time.deltaTime;
                    p.x = Mathf.Clamp(item.xBase + Mathf.Sin(item.fase) * item.ondaAmplitude, -limiteX, limiteX);
                }

                // Teleguiado: persegue o cubo de lado, mas para de corrigir
                // quando chega perto, para dar chance de desviar.
                if (item.perseguicao > 0f && p.z - zJogador > 6f)
                    p.x = Mathf.MoveTowards(p.x, caixaJogador.center.x, item.perseguicao * Time.deltaTime);

                t.position = p;

                if (BateuEmObstaculo(item))
                {
                    Remover(i);
                    continue;
                }
            }

            if (item.obstaculoSolar != null)
            {
                Bounds limites = item.Limites;
                if (item.obstaculoSolar.BloqueiaPassagem)
                {
                    Bounds caixaAtual = jogador.Limites;
                    bool sobrepoeFaixa = caixaAtual.min.x < limites.max.x && caixaAtual.max.x > limites.min.x;
                    bool sobrepoeAltura = caixaAtual.min.y < limites.max.y && caixaAtual.max.y > limites.min.y;
                    bool sobrepoeComprimento = caixaAtual.min.z < limites.max.z && caixaAtual.max.z > limites.min.z;
                    if (sobrepoeFaixa && sobrepoeAltura && sobrepoeComprimento)
                    {
                        bool veioDaEsquerda = anterior.max.x <= limites.min.x;
                        bool veioDaDireita = anterior.min.x >= limites.max.x;
                        if (veioDaEsquerda || veioDaDireita)
                        {
                            int direcao = veioDaEsquerda ? -1 : 1;
                            float limiteLateral = veioDaEsquerda
                                ? limites.min.x - caixaAtual.extents.x - 0.02f
                                : limites.max.x + caixaAtual.extents.x + 0.02f;
                            jogador.BloquearMovimentoLateral(limiteLateral);
                            int faixaLivre = EncontrarFaixaLivre(item, direcao);
                            if (faixaLivre >= 0) jogador.DesviarParaFaixa(faixaLivre, false);
                        }
                        else
                        {
                            int faixaLivre = EncontrarFaixaLivre(item, 0);
                            if (faixaLivre < 0)
                                faixaLivre = Mathf.Clamp(jogador.FaixaAtual + (jogador.FaixaAtual < Faixas - 1 ? 1 : -1), 0, Faixas - 1);
                            jogador.DesviarParaFaixa(faixaLivre, true);
                        }
                        caixaJogador = jogador.Limites;
                        if (!item.atravessado)
                        {
                            item.atravessado = true;
                            if (!jogador.Invencivel && jogador.ReceberDano(25f))
                            {
                                CameraFollow.Tremer(0.24f, 0.32f);
                                jogo.SomDeImpacto();
                                if (jogo.Estado == EstadoJogo.FimDeJogo) return;
                            }
                        }
                        continue;
                    }
                }
                if (item.atravessado) continue;
                if (caixaJogador.min.z < limites.min.z - 8f && caixaJogador.max.z < limites.min.z) continue;
                if (!item.obstaculoSolar.Intersecta(anterior, caixaJogador))
                {
                    RegistrarTravessia(item, limites, anterior, caixaJogador, jogo);
                    continue;
                }
            }
            else
            {
                Bounds anteriorRelativo = anterior;
                anteriorRelativo.center += t.position - posicaoAnteriorDoItem;
                if (!item.Intersects(anteriorRelativo, caixaJogador)) continue;
            }

            switch (item.tipo)
            {
                case TipoItem.PowerUp:
                {
                    PoderSolar poderColetado = item.poder;
                    Remover(i);
                    jogo.AtivarPoder(poderColetado);
                    if (poderColetado != PoderSolar.Portal)
                        Object.FindAnyObjectByType<MeteorChallenge>()?.AlternarPorColeta();
                    return;
                }
                case TipoItem.Moeda:
                {
                    bool corCorreta = item.corId == jogador.CorId;
                    AtomCoinVisual visualMoeda = item.GetComponentInChildren<AtomCoinVisual>();
                    if (visualMoeda != null) visualMoeda.Coletar(jogador.VisualSolar != null ? jogador.VisualSolar : jogador.transform);
                    jogo.ColetarMoeda(corCorreta);
                    Remover(i);
                    if (jogo.Estado == EstadoJogo.FimDeJogo) return;
                    break;
                }
                case TipoItem.Obstaculo:
                {
                    if (item.atravessado) break;
                    item.atravessado = true;
                    ColorPortalVisual portal = item.corId >= 0 ? item.GetComponent<ColorPortalVisual>() : null;
                    if (item.corId >= 0 && item.corId == jogador.CorId)
                    {
                        if (portal != null) portal.Atravessar(true);
                        jogo.BonusDeCor();
                        break;
                    }

                    if (portal != null) portal.Atravessar(false);
                    if (item.obstaculoSolar != null) item.obstaculoSolar.Sinalizar(false);
                    if (jogador.Invencivel) break;
                    if (jogador.ReceberDano(25f))
                    {
                        CameraFollow.Tremer(0.24f, 0.32f);
                        if (jogo.Estado == EstadoJogo.FimDeJogo) return;
                        if (item.obstaculoSolar != null) jogo.SomDeImpacto();
                    }
                    break;
                }
            }
        }
    }

    int EncontrarFaixaLivre(TrackItem origem, int direcaoPreferida)
    {
        int atual = jogador.FaixaAtual;
        Bounds caixaBase = jogador.Limites;
        for (int distancia = 1; distancia < Faixas; distancia++)
        {
            int primeiroLado = direcaoPreferida == 0 ? -1 : direcaoPreferida;
            for (int tentativa = 0; tentativa < 2; tentativa++)
            {
                int lado = tentativa == 0 ? primeiroLado : -primeiroLado;
                int faixa = atual + lado * distancia;
                if (faixa < 0 || faixa >= Faixas) continue;
                Bounds candidata = caixaBase;
                candidata.center = new Vector3(jogador.PosicaoXDaFaixa(faixa), caixaBase.center.y, caixaBase.center.z);
                bool ocupada = false;
                for (int i = 0; i < itens.Count; i++)
                {
                    TrackItem outro = itens[i];
                    if (outro == null || outro == origem || outro.atravessado || outro.tipo != TipoItem.Obstaculo) continue;
                    bool colidiu = outro.obstaculoSolar != null
                        ? outro.obstaculoSolar.Intersecta(candidata, candidata)
                        : outro.Intersects(candidata);
                    if (!colidiu) continue;
                    ocupada = true;
                    break;
                }
                if (!ocupada) return faixa;
            }
        }
        return -1;
    }

    static void RegistrarTravessia(TrackItem item, Bounds limites, Bounds anterior, Bounds atual, GameManager jogo)
    {
        if (atual.min.z <= limites.max.z) return;
        item.atravessado = true;
        if (!item.obstaculoSolar.SomDeTravessia || anterior.min.z > limites.max.z) return;

        float fracao = Mathf.InverseLerp(anterior.min.z, atual.min.z, limites.max.z);
        float x = Mathf.Lerp(anterior.center.x, atual.center.x, fracao);
        if (x < limites.min.x || x > limites.max.x) return;
        item.obstaculoSolar.Sinalizar(true);
        jogo.SomDeTravessia();
    }

    bool BateuEmObstaculo(TrackItem projetil)
    {
        Bounds caixa = projetil.Limites;
        for (int i = 0; i < itens.Count; i++)
        {
            TrackItem outro = itens[i];
            if (outro == null || outro == projetil || outro.projetil) continue;
            if (outro.tipo == TipoItem.Obstaculo && outro.Intersects(caixa)) return true;
        }
        return false;
    }

    void Remover(int indice)
    {
        if (itens[indice] != null) Destroy(itens[indice].gameObject);
        itens.RemoveAt(indice);
    }

    // ---------- Geração ----------

    /// <summary>Cria uma fileira em Z e devolve a distância até a próxima.</summary>
    float CriarFileira(float z, GameManager jogo)
    {
        float d = jogo.Dificuldade;
        float vel = jogo.Velocidade;
        float manobra = Mathf.Max(jogador.TempoNoAr + PlayerController.TempoPreparoPulo, jogador.duracaoDeslize);
        float intervalo = Mathf.Max(Mathf.Lerp(tempoReacaoInicial, tempoReacaoFinal, d), manobra + 0.26f);
        float espaco = jogo.VelocidadePrevista(z - jogador.transform.position.z + 20f)
            * intervalo * Random.Range(1f, 1.16f) + 2f;

        float inicioVao = z;
        if (jogo.TempoDeJogo >= inicioBuracos && z >= proximoBuracoZ && Random.value < chanceBuraco)
        {
            // Fileira especial: um mini buraco negro sozinho numa faixa.
            CriarMiniBuraco(z);
            espaco *= 1.3f;
            proximoBuracoZ = z + Random.Range(240f, 400f);
        }
        else if (!jogo.EmFendaQuasar && passoPadrao == 0 && z > zInicial + 120f && Random.value < chanceParedeDeCor)
        {
            CriarParedeDeCor(z);
            espaco *= 1.15f;
        }
        else if ((jogo.EmFendaQuasar && Random.value < 0.74f) || (!jogo.EmFendaQuasar && z > zInicial + 95f && Random.value < 0.14f))
        {
            espaco = CriarFileiraDeCaixasContinuas(z, vel, jogo.EmFendaQuasar, out float comprimentoParede);
            inicioVao = z + comprimentoParede;
        }
        else if (jogo.EmFendaQuasar && Random.value < 0.55f)
        {
            espaco = CriarFileiraDeCaixasIndustriais(z, vel, d);
        }
        else
        {
            Obst[] fila = MontarFila(d);
            for (int f = 0; f < Faixas; f++)
                if (fila[f] != Obst.Nenhum) CriarObstaculos(fila[f], f, z, jogo.EmFendaQuasar);

            // As moedas sugerem a rota, incluindo a faixa vizinha quando a anterior está bloqueada.
            float chanceMoedaAtual = jogo.EmFendaQuasar ? Mathf.Min(0.92f, chanceMoedas + 0.20f) : chanceMoedas;
            if (Random.value < chanceMoedaAtual)
                CriarMoedas(faixaRota, z, fila[faixaRota], vel);
        }

        float vaoLivre = (z + espaco) - inicioVao;
        float zMeio = inicioVao + vaoLivre * 0.5f;
        if (vaoLivre > 8f && jogo.TempoDeJogo >= proximoPowerUpEm)
        {
            CriarPowerUp(Random.Range(0, Faixas), zMeio);
            proximoPowerUpEm = jogo.TempoDeJogo + IntervaloNormal;
        }
        else if (vaoLivre > 12f && Random.value < 0.3f)
        {
            CriarMoedas(Random.Range(0, Faixas), zMeio, Obst.Nenhum, vel);
        }

        // Asteroide ao lado da pista para o estilingue gravitacional.
        if (jogo.TempoDeJogo >= inicioEstilingue && zMeio >= proximoEstilingueZ)
        {
            CriarEstilingue(zMeio);
            proximoEstilingueZ = zMeio + Random.Range(300f, 480f);
        }

        return espaco;
    }

    // Cada padrão alterna os dois gestos e fecha com uma troca para uma faixa adjacente.
    Obst[] MontarFila(float dificuldade)
    {
        var fila = new Obst[Faixas];
        int faixaAnterior = faixaRota;
        if (passoPadrao == 0) comecaComPulo = Random.value < 0.5f;

        if (passoPadrao == 2)
        {
            faixaRota = FaixaVizinha(faixaAnterior);
            fila[faixaAnterior] = Obst.Baixo | Obst.Barra;
        }
        else
        {
            bool pular = passoPadrao == 0 ? comecaComPulo : !comecaComPulo;
            fila[faixaRota] = pular ? Obst.Baixo : Obst.Barra;
        }

        int alternativa = Faixas > 1 ? FaixaVizinha(faixaRota) : faixaRota;
        for (int f = 0; f < Faixas; f++)
        {
            if (f == faixaRota || f == alternativa || fila[f] != Obst.Nenhum) continue;
            if (Random.value < Mathf.Lerp(0.26f, 0.80f, dificuldade))
                fila[f] = Random.value < 0.5f ? Obst.Baixo : Obst.Barra;
        }

        passoPadrao = (passoPadrao + 1) % (Faixas > 1 ? 3 : 2);
        return fila;
    }

    int FaixaVizinha(int faixa)
    {
        if (faixa == 0) return 1;
        if (faixa == Faixas - 1) return faixa - 1;
        return faixa + (Random.value < 0.5f ? -1 : 1);
    }

    float CriarFileiraDeCaixasContinuas(float z, float vel, bool estiloPreto, out float comprimento)
    {
        comprimento = estiloPreto ? Random.Range(11f, 22f) : Random.Range(10f, 18f);
        int faixaLivre = faixaRota;
        int alternativa = Faixas > 1 ? FaixaVizinha(faixaLivre) : faixaLivre;
        int criadas = 0;
        float chanceSegundaParede = estiloPreto ? 0.72f : 0.55f;

        for (int f = 0; f < Faixas; f++)
        {
            if (f == faixaLivre || (Faixas > 3 && f == alternativa)) continue;
            if (criadas == 0 || Random.value < chanceSegundaParede)
            {
                var caixa = ObstaculoSolar.CriarCaixaContinua(transform,
                    new Vector3(jogador.PosicaoXDaFaixa(f), 0f, z), jogador.larguraFaixa, comprimento, estiloPreto);
                Registrar(caixa.gameObject, TipoItem.Obstaculo, caixa.Limites.size).obstaculoSolar = caixa;
                criadas++;
            }
        }

        if (criadas == 0 && Faixas > 1)
        {
            int f = (faixaLivre + 1) % Faixas;
            var caixa = ObstaculoSolar.CriarCaixaContinua(transform,
                new Vector3(jogador.PosicaoXDaFaixa(f), 0f, z), jogador.larguraFaixa, comprimento, estiloPreto);
            Registrar(caixa.gameObject, TipoItem.Obstaculo, caixa.Limites.size).obstaculoSolar = caixa;
        }

        if (Random.value < 0.85f)
            CriarMoedas(faixaLivre, z + comprimento * 0.5f, Obst.Nenhum, vel);

        faixaRota = Faixas > 1 ? FaixaVizinha(faixaLivre) : faixaLivre;
        float folga = estiloPreto ? Mathf.Max(9.5f, vel * 0.76f) : Mathf.Max(11f, vel * 0.85f);
        return comprimento + folga;
    }

    float CriarFileiraDeCaixasIndustriais(float z, float vel, float dificuldade)
    {
        int faixaLivre = faixaRota;
        int criadas = 0;
        for (int f = 0; f < Faixas; f++)
        {
            if (f == faixaLivre) continue;
            if (criadas == 0 || Random.value < Mathf.Lerp(0.35f, 0.65f, dificuldade))
            {
                var caixa = ObstaculoSolar.CriarCaixa(transform,
                    new Vector3(jogador.PosicaoXDaFaixa(f), 0f, z), jogador.larguraFaixa, true);
                Registrar(caixa.gameObject, TipoItem.Obstaculo, caixa.Limites.size).obstaculoSolar = caixa;
                criadas++;
            }
        }
        if (Random.value < 0.82f)
            CriarMoedas(faixaLivre, z, Obst.Nenhum, vel);

        faixaRota = Faixas > 1 ? FaixaVizinha(faixaLivre) : faixaLivre;
        return Mathf.Max(13f, vel * 0.95f);
    }

    void CriarObstaculos(Obst tipo, int faixa, float z, bool estiloPreto)
    {
        var posicao = new Vector3(jogador.PosicaoXDaFaixa(faixa), 0f, z);
        // No bloqueio duplo, só a barreira leva as marcas de piso. Ambos mantêm colisões próprias.
        if ((tipo & Obst.Baixo) != 0)
        {
            var piramide = ObstaculoSolar.Criar(transform, posicao, jogador.larguraFaixa, true, tipo == Obst.Baixo, estiloPreto);
            Registrar(piramide.gameObject, TipoItem.Obstaculo, piramide.Limites.size).obstaculoSolar = piramide;
        }
        if ((tipo & Obst.Barra) != 0)
        {
            var barreira = ObstaculoSolar.Criar(transform, posicao, jogador.larguraFaixa, false, tipo == Obst.Barra, estiloPreto);
            Registrar(barreira.gameObject, TipoItem.Obstaculo, barreira.Limites.size).obstaculoSolar = barreira;
        }
    }

    /// <summary>
    /// Muro de tijolos em todas as faixas. Só passa quem estiver da mesma cor.
    /// Pode vir de uma cor só (troque a cor do Sol) ou com uma cor por faixa
    /// (troque para a cor primária/inversa certa ou vá para a faixa certa).
    /// </summary>
    void CriarParedeDeCor(float z)
    {
        int quantidadeCores = PlayerController.Cores.Length;
        bool corUnica = Random.value < 0.6f;
        int corBase = Random.Range(0, quantidadeCores);
        Vector3 tamanho = new Vector3(jogador.larguraFaixa, 3.2f, 0.45f);

        for (int f = 0; f < Faixas; f++)
        {
            int cor = corUnica ? corBase : Random.Range(0, quantidadeCores);

            TrackItem item = Registrar(ColorPortalVisual.Criar(transform,
                new Vector3(jogador.PosicaoXDaFaixa(f), tamanho.y / 2f, z), tamanho, cor),
                TipoItem.Obstaculo, tamanho);
            item.corId = cor;
            item.gameObject.AddComponent<DeformacaoPeloPoco>();
        }
    }

    /// <summary>Projétil disparado por um inimigo a partir de "origem".</summary>
    public void CriarProjetil(Vector3 origem, TipoProjetil tipo = TipoProjetil.Normal)
    {
        if (emChuvaDeMeteoros) return;
        GameObject obj;
        Vector3 tamanho;
        float velocidade = velocidadeProjetil;
        float alturaVoo = 0.5f;

        switch (tipo)
        {
            case TipoProjetil.Alto:
                // Lâmina alta: do vão de 0,82 para cima (acima do Limites.max.y = 0,665 ao deslizar).
                tamanho = new Vector3(0.9f, 1.9f, 0.35f);
                alturaVoo = 0.82f + tamanho.y / 2f;
                Color violeta = new Color(0.65f, 0.3f, 1f);
                obj = Visual.Forma(PrimitiveType.Cube, "ProjetilAlto", transform,
                    origem, tamanho, violeta * 0.75f, raio: 0f);
                for (int lado = -1; lado <= 1; lado += 2)
                    Visual.Forma(PrimitiveType.Cube, "Friso da barreira", obj.transform,
                        new Vector3(0f, lado * 0.48f, -0.50f), new Vector3(0.96f, 0.030f, 0.16f),
                        violeta, true, raio: 0f);
                break;

            case TipoProjetil.Rapido:
                tamanho = Vector3.one * 0.42f;
                velocidade *= 1.7f;
                obj = CriarTiroLuminoso("ProjetilRapido", origem, tamanho, new Color(1f, 0.9f, 0.2f));
                // Rastro esticado para passar a ideia de velocidade.
                Visual.Forma(PrimitiveType.Cube, "Rastro", obj.transform,
                    new Vector3(0f, 0f, 1.6f), new Vector3(0.18f, 0.18f, 2.4f), new Color(1f, 0.9f, 0.2f), true, raio: 0f);
                break;

            case TipoProjetil.Onda:
                tamanho = Vector3.one * 0.55f;
                obj = CriarTiroLuminoso("ProjetilOnda", origem, tamanho, new Color(1f, 0.3f, 0.8f));
                break;

            case TipoProjetil.Teleguiado:
                tamanho = Vector3.one * 0.6f;
                velocidade *= 0.8f;
                obj = CriarTiroLuminoso("ProjetilTeleguiado", origem, tamanho, new Color(0.5f, 1f, 0.95f));
                // Anel em volta para diferenciar dos outros.
                Visual.Forma(PrimitiveType.Cube, "Anel", obj.transform,
                    Vector3.zero, new Vector3(1.7f, 0.075f, 1.7f), new Color(0.5f, 1f, 0.95f), true, raio: 0f);
                break;

            default:
                tamanho = Vector3.one * 0.55f;
                obj = CriarTiroLuminoso("Projetil", origem, tamanho, new Color(1f, 0.1f, 0.15f));
                break;
        }

        TrackItem item = Registrar(obj, TipoItem.Obstaculo, tamanho);
        item.projetil = true;
        item.velocidadeZ = -velocidade;
        item.alturaVoo = alturaVoo;
        item.xBase = origem.x;

        if (tipo == TipoProjetil.Onda)
        {
            item.ondaAmplitude = jogador.larguraFaixa;
            item.ondaFrequencia = 3.2f;
        }
        else if (tipo == TipoProjetil.Teleguiado)
        {
            item.perseguicao = 2.5f;
            item.girar = true;
        }
    }

    GameObject CriarTiroLuminoso(string nome, Vector3 origem, Vector3 tamanho, Color cor)
    {
        GameObject tiro = Visual.Forma(PrimitiveType.Sphere, nome, transform, origem, tamanho, cor * 0.82f);
        Visual.Forma(PrimitiveType.Sphere, "Ponta luminosa", tiro.transform,
            new Vector3(0f, 0f, -0.41f), new Vector3(0.37f, 0.37f, 0.23f), cor, true);
        return tiro;
    }

    /// <summary>
    /// A nave Kamikaze, ao mergulhar, passa a se comportar como um projétil:
    /// desce até a pista, voa contra o jogador e explode se bater em obstáculo.
    /// </summary>
    public void AdotarKamikaze(GameObject nave, Vector3 tamanho)
    {
        if (emChuvaDeMeteoros) { Destroy(nave); return; }
        TrackItem item = Registrar(nave, TipoItem.Obstaculo, tamanho);
        item.projetil = true;
        item.velocidadeZ = -velocidadeProjetil * 1.5f;
        item.alturaVoo = tamanho.y / 2f + 0.1f;
        item.perseguicao = 1.5f;
    }

    void CriarMoedas(int faixa, float z, Obst sobre, float vel)
    {
        const int quantidade = 5;
        int corDaFileira = Random.Range(0, PlayerController.Cores.Length);
        float x = jogador.PosicaoXDaFaixa(faixa);

        // Sobre obstáculo baixo as moedas formam o arco do pulo.
        bool arco = sobre == Obst.Baixo;
        float passo = arco ? vel * jogador.TempoNoAr / 6f : 1.6f;

        for (int i = 0; i < quantidade; i++)
        {
            float dz = (i - (quantidade - 1) / 2f) * passo;
            float y;

            if (arco)
            {
                float t = dz / vel;
                float subida = Mathf.Max(0f, jogador.AlturaMaximaPulo - 0.5f * jogador.GravidadeAtual * t * t);
                y = 0.5f + subida;
            }
            else if (sobre == Obst.Barra) y = 0.3f;  // rente ao chão, por baixo da barra
            else y = 0.7f;

            int corId = corDaFileira;
            Color cor = PlayerController.Cores[corId];
            GameObject moeda = AtomCoinVisual.Criar(transform, new Vector3(x, y, z + dz), corId);
            TrackItem item = Registrar(moeda, TipoItem.Moeda, Vector3.one * 0.9f);
            item.corId = corId;
            item.girar = false; // O átomo anima apenas o visual, preservando a colisão.
        }
    }

    public void EntrarNaChuvaDeMeteoros(int faixaSegura)
    {
        emChuvaDeMeteoros = true;
        proximoPowerUpEm = GameManager.Instancia.TempoDeJogo + EsperaNaChuva;
        faixaSeguraDaChuva = faixaSegura;
        proximaFileiraDeMoedasDaChuva = Mathf.Max(proximoZ, jogador.transform.position.z + 18f);
        for (int i = itens.Count - 1; i >= 0; i--)
        {
            if (itens[i] == null || (itens[i].tipo != TipoItem.Obstaculo && itens[i].tipo != TipoItem.PowerUp)) continue;
            itens[i].gameObject.SetActive(false);
            Remover(i);
        }
        if (inimigoAtual != null)
        {
            inimigoAtual.gameObject.SetActive(false);
            Destroy(inimigoAtual.gameObject);
            inimigoAtual = null;
        }
    }

    public void SairDaChuvaDeMeteoros()
    {
        if (!emChuvaDeMeteoros) return;
        emChuvaDeMeteoros = false;
        GameManager jogo = GameManager.Instancia;
        if (jogo == null || jogador == null) return;
        float margem = Mathf.Min(distanciaVisao - 1f, jogo.VelocidadePrevista(45f) * 1.4f + 5f);
        proximoZ = jogador.transform.position.z + Mathf.Max(4f, margem);
        proximoInimigo = Mathf.Max(proximoInimigo, jogo.TempoDeJogo + 4f);
        proximoPowerUpEm = jogo.TempoDeJogo + EsperaAposChuva;
    }

    /// <summary>Limpa os itens da largura antiga e retoma a geração para a nova quantidade de faixas.</summary>
    public void ReconfigurarParaFase()
    {
        itemPortalFase2 = null;
        for (int i = itens.Count - 1; i >= 0; i--)
        {
            if (itens[i] != null) itens[i].gameObject.SetActive(false);
            Remover(i);
        }
        if (inimigoAtual != null)
        {
            inimigoAtual.gameObject.SetActive(false);
            Destroy(inimigoAtual.gameObject);
            inimigoAtual = null;
        }
        if (jogador == null) return;
        faixaRota = Mathf.Clamp(jogador.FaixaAtual, 0, Mathf.Max(0, Faixas - 1));
        passoPadrao = 0;
        if (emChuvaDeMeteoros)
            faixaSeguraDaChuva = Mathf.Clamp(faixaSeguraDaChuva, 0, Mathf.Max(0, Faixas - 1));

        float zJogador = jogador.transform.position.z;
        GameManager jogo = GameManager.Instancia;
        float vel = jogo != null ? jogo.Velocidade : 12f;
        proximoZ = zJogador + Mathf.Max(18f, vel * 1.1f);
        if (jogo != null) proximoInimigo = Mathf.Max(proximoInimigo, jogo.TempoDeJogo + 4.5f);
        caixaAnterior = jogador.Limites;
    }

    void CriarMiniBuraco(float z)
    {
        int faixa = Random.Range(0, Faixas);
        GameObject buraco = MiniBuracoNegro.Criar(transform,
            new Vector3(jogador.PosicaoXDaFaixa(faixa), 0.55f, z), faixa, jogador);
        // Colisão bem alta: pular ou deslizar não livra quem está na faixa do buraco.
        Registrar(buraco, TipoItem.Obstaculo, new Vector3(1.05f, 20f, 1.05f));
    }

    void CriarEstilingue(float z)
    {
        int lado = Random.value < 0.5f ? -1 : 1;
        GameObject corpo = EstilingueGravitacional.Criar(transform, z, lado, jogador);
        Registrar(corpo, TipoItem.Estilingue, Vector3.zero);
    }

    /// <summary>
    /// O Sol passou pelo asteroide: na faixa da borda daquele lado ganha o impulso completo;
    /// uma faixa mais para dentro ganha um impulso menor.
    /// </summary>
    void AvaliarEstilingue(TrackItem item, GameManager jogo)
    {
        EstilingueGravitacional estilingue = item.GetComponent<EstilingueGravitacional>();
        if (estilingue == null) return;
        int distancia = Mathf.Abs(jogador.FaixaAtual - estilingue.FaixaRente);
        if (distancia > 1) return;
        bool rente = distancia == 0;
        int pontos = jogo.Estilingue(rente ? 150 : 60, rente ? 1f : 0.45f);
        estilingue.Usar();
        CameraFollow.Tremer(0.25f, rente ? 0.22f : 0.12f);
        GameplayHud.Avisar(rente ? "ESTILINGUE GRAVITACIONAL!" : "ESTILINGUE", "+" + pontos + " pontos e impulso",
            estilingue.cor, 1.8f);
    }

    // ---------- Curvatura do horizonte ----------

    void LateUpdate()
    {
        if (curvaturaRemovida) AplicarCurvatura();
    }

    /// <summary>
    /// Desce e inclina cada objeto conforme a curvatura da pista no seu z (e, nos objetos
    /// que não se deformam vértice a vértice, acompanha a onda gravitacional).
    /// </summary>
    void AplicarCurvatura()
    {
        curvaturaRemovida = false;
        Vector3 posJogador = jogador != null ? jogador.transform.position : Vector3.zero;
        for (int i = 0; i < itens.Count; i++)
        {
            TrackItem item = itens[i];
            if (item == null) continue;
            Transform t = item.transform;
            if (!item.deformavelVerificado)
            {
                item.deformavelVerificado = true;
                item.deformavel = item.GetComponent<DeformacaoPeloPoco>() != null;
            }
            float z = t.position.z;
            float queda = CampoGravitacional.Queda(z);
            if (!item.deformavel && item.tipo != TipoItem.Estilingue)
                queda += CampoGravitacional.OndaPlana(z);
            float inclinacao = CampoGravitacional.Inclinacao(z);
            if (Mathf.Abs(queda) >= 0.0001f || inclinacao >= 0.001f)
            {
                t.position -= Vector3.up * queda;
                if (inclinacao > 0.001f) t.Rotate(Vector3.right, inclinacao, Space.World);
                item.quedaAplicada = queda;
                item.inclinacaoAplicada = inclinacao;
            }
            AplicarAtracao(item, t, posJogador);
        }
    }

    /// <summary>
    /// Limite de visão gravitacional: longe, o objeto é engolido (não aparece); chegando perto,
    /// sai esticado, fino e puxado em direção ao buraco negro, e se solta aos poucos.
    /// </summary>
    static void AplicarAtracao(TrackItem item, Transform t, Vector3 posJogador)
    {
        if (!AtracaoDoBuracoNegro.Ativa) return;
        AtracaoDoBuracoNegro.Efeito efeito = AtracaoDoBuracoNegro.Calcular(t.position, posJogador);
        if (efeito.oculto)
        {
            OcultarItem(item, true);
            return;
        }
        if (item.ocultoPelaAtracao) OcultarItem(item, false);
        if (efeito.liberdade >= 0.999f) return;

        item.escalaOriginal = t.localScale;
        item.escalaAlterada = true;
        float tamanho = Mathf.Max(efeito.tamanho, 0.01f);
        t.localScale = Vector3.Scale(item.escalaOriginal,
            new Vector3(efeito.afinar, efeito.esticar, efeito.afinar) * tamanho);
        t.position += efeito.deslocamento;
        item.deslocamentoAtracao = efeito.deslocamento;
    }

    static void OcultarItem(TrackItem item, bool ocultar)
    {
        // Ao reaparecer, busca de novo: pega também partes criadas depois.
        if (item.renderizadores == null || !ocultar)
            item.renderizadores = item.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in item.renderizadores)
            if (r != null) r.forceRenderingOff = ocultar;
        item.ocultoPelaAtracao = ocultar;
    }

    void RestaurarCurvatura()
    {
        curvaturaRemovida = true;
        for (int i = 0; i < itens.Count; i++)
        {
            TrackItem item = itens[i];
            if (item == null) continue;
            if (item.escalaAlterada)
            {
                item.transform.localScale = item.escalaOriginal;
                item.escalaAlterada = false;
            }
            if (item.deslocamentoAtracao != Vector3.zero)
            {
                item.transform.position -= item.deslocamentoAtracao;
                item.deslocamentoAtracao = Vector3.zero;
            }
            if (item.quedaAplicada == 0f && item.inclinacaoAplicada == 0f) continue;
            Transform t = item.transform;
            if (item.inclinacaoAplicada != 0f) t.Rotate(Vector3.right, -item.inclinacaoAplicada, Space.World);
            t.position += Vector3.up * item.quedaAplicada;
            item.quedaAplicada = 0f;
            item.inclinacaoAplicada = 0f;
        }
    }

    TrackItem Registrar(GameObject obj, TipoItem tipo, Vector3 tamanho)
    {
        TrackPlanarReflection.IncluirObjeto(obj);
        TrackItem item = obj.AddComponent<TrackItem>();
        item.tipo = tipo;
        item.formaPoliedro = obj.GetComponent<PolyhedronHitShape>();
        item.tamanho = tamanho;
        itens.Add(item);
        return item;
    }
}

