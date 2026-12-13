using System.Collections.Generic;
using UnityEngine;

/// <summary>Modelo neon e volumes de colisão dos obstáculos fixos da pista.</summary>
public sealed class ObstaculoSolar : MonoBehaviour
{
    public const float AlturaPiramide = 0.72f;
    public const float VaoDaBarreira = 0.79f;
    public const float ProfundidadePiramide = 0.95f;
    public const float ProfundidadeBarreira = 0.48f;
    static readonly Color Laranja = new Color(1f, 0.36f, 0.045f);
    static readonly Color Vermelho = new Color(1f, 0.095f, 0.045f);
    static readonly Color GrafiteEscuro = new Color(0.14f, 0.14f, 0.16f);
    static readonly Color PretoObsidiana = new Color(0.016f, 0.016f, 0.020f);
    static readonly Color CaixaEscura = new Color(0.026f, 0.029f, 0.036f);
    static readonly Color MolduraAco = new Color(0.072f, 0.078f, 0.092f);
    static readonly Color AmbarAlerta = new Color(0.92f, 0.52f, 0.10f);
    static Mesh malhaPiramide;
    static Material materialFaiscas;

    readonly List<BoxCollider> volumes = new List<BoxCollider>(3);
    Renderer[] emissores;
    ParticleSystem faiscas;
    MaterialPropertyBlock propriedades;
    Color cor;
    bool modoPreto;
    Bounds envelope;
    float pulsoAte;
    bool passagemLimpa;
    public bool SomDeTravessia { get; private set; }
    public bool BloqueiaPassagem { get; private set; }
    public Bounds Limites => new Bounds(transform.position + envelope.center, envelope.size);

    public static ObstaculoSolar Criar(Transform pai, Vector3 posicao, float larguraFaixa, bool piramide, bool singelo, bool estiloPreto = false)
    {
        var raiz = new GameObject(piramide ? "Pirâmide de salto" : "Barreira suspensa");
        raiz.transform.SetParent(pai, false);
        raiz.transform.localPosition = posicao;
        var obstaculo = raiz.AddComponent<ObstaculoSolar>();
        obstaculo.modoPreto = estiloPreto;
        obstaculo.BloqueiaPassagem = estiloPreto;
        obstaculo.cor = estiloPreto ? GrafiteEscuro : (piramide ? Laranja : Vermelho);
        obstaculo.SomDeTravessia = singelo;
        if (piramide) obstaculo.MontarPiramide(larguraFaixa * 0.85f);
        else obstaculo.MontarBarreira(larguraFaixa * 0.87f);
        if (singelo || !piramide) obstaculo.MontarFaixasDeAviso(larguraFaixa);
        obstaculo.CriarFaiscas(piramide ? AlturaPiramide : VaoDaBarreira);
        obstaculo.propriedades = new MaterialPropertyBlock();
        return obstaculo;
    }

    /// <summary>Cria uma fileira contínua de caixas metálicas ao longo do eixo Z (obstáculo longo que exige troca de faixa).</summary>
    public static ObstaculoSolar CriarCaixaContinua(Transform pai, Vector3 posicaoInicio, float larguraFaixa, float comprimento, bool estiloPreto)
    {
        comprimento = Mathf.Max(4f, comprimento);
        var raiz = new GameObject("CaixasContinuas");
        raiz.transform.SetParent(pai, false);
        raiz.transform.localPosition = posicaoInicio + Vector3.forward * (comprimento * 0.5f);
        var obstaculo = raiz.AddComponent<ObstaculoSolar>();
        obstaculo.modoPreto = estiloPreto;
        obstaculo.BloqueiaPassagem = true;
        obstaculo.cor = estiloPreto ? GrafiteEscuro : Laranja;
        obstaculo.SomDeTravessia = true;
        obstaculo.MontarCaixasContinuas(larguraFaixa * 0.84f, comprimento);
        obstaculo.CriarFaiscas(1.1f);
        obstaculo.propriedades = new MaterialPropertyBlock();
        return obstaculo;
    }

    /// <summary>Cria uma única caixa de carga industrial ocupando uma faixa.</summary>
    public static ObstaculoSolar CriarCaixa(Transform pai, Vector3 posicao, float larguraFaixa, bool estiloPreto)
    {
        var raiz = new GameObject("CaixaIndustrial");
        raiz.transform.SetParent(pai, false);
        raiz.transform.localPosition = posicao;
        var obstaculo = raiz.AddComponent<ObstaculoSolar>();
        obstaculo.modoPreto = estiloPreto;
        obstaculo.BloqueiaPassagem = true;
        obstaculo.cor = estiloPreto ? GrafiteEscuro : Laranja;
        obstaculo.SomDeTravessia = true;
        float largura = larguraFaixa * 0.84f;
        float profundidade = larguraFaixa * 0.84f;
        const float altura = 1.62f;
        Material matCorpo = Visual.MatMetal(CaixaEscura, 0.45f);
        Material matMoldura = Visual.MatMetal(MolduraAco, 0.72f);
        Material matAmbar = Visual.Mat(AmbarAlerta, true);
        obstaculo.MontarModuloCaixa(0f, largura, altura, profundidade, true, matCorpo, matMoldura, matAmbar);
        // A hitbox acompanha a altura real: o Sol ainda pode saltar por cima.
        obstaculo.AdicionarVolume(altura * 0.5f,
            new Vector3(largura + 0.08f, altura, profundidade + 0.08f));
        obstaculo.CriarFaiscas(altura * 0.65f);
        obstaculo.propriedades = new MaterialPropertyBlock();
        return obstaculo;
    }

    void MontarPiramide(float largura)
    {
        float y = AlturaPiramide, z = ProfundidadePiramide;
        if (malhaPiramide == null) malhaPiramide = CriarMalhaPiramide();
        var corpo = new GameObject("Liga metálica");
        corpo.transform.SetParent(transform, false);
        corpo.transform.localScale = new Vector3(largura, y, z);
        corpo.AddComponent<MeshFilter>().sharedMesh = malhaPiramide;
        corpo.AddComponent<MeshRenderer>().sharedMaterial = modoPreto ? Visual.MatMetal(PretoObsidiana, 0.35f) : TechObstacleMaterials.Obter(false);

        Vector3[] basePiramide = Cantos(largura, z);
        var brilho = new List<Renderer>(8);
        for (int i = 0; i < basePiramide.Length; i++)
        {
            brilho.Add(Trilho("Aresta iluminada", basePiramide[i], Vector3.up * y, 0.038f));
            brilho.Add(Trilho("Base iluminada", basePiramide[i], basePiramide[(i + 1) % 4], 0.038f));
        }
        emissores = brilho.ToArray();

        // Cada faixa cabe dentro da pirâmide na parte mais estreita da faixa.
        float[] alturas = { 0f, 0.24f, 0.44f, 0.66f };
        float[] proporcoes = { 0.66f, 0.38f, 0.08f };
        for (int i = 0; i < proporcoes.Length; i++)
            AdicionarVolume((alturas[i] + alturas[i + 1]) * 0.5f,
                new Vector3(largura * proporcoes[i], alturas[i + 1] - alturas[i], z * proporcoes[i]));
    }

    void MontarBarreira(float largura)
    {
        const float topo = 2.33f;
        float altura = topo - VaoDaBarreira;
        float centro = VaoDaBarreira + altura * 0.5f;
        var chassi = Visual.Forma(PrimitiveType.Cube, "Painel suspenso", transform, Vector3.up * centro,
            new Vector3(largura, altura, ProfundidadeBarreira), cor, raio: 0f);
        chassi.GetComponent<Renderer>().sharedMaterial = modoPreto ? Visual.MatMetal(PretoObsidiana, 0.35f) : TechObstacleMaterials.Obter(false);

        float frente = -ProfundidadeBarreira * 0.5f - 0.024f;
        float metade = largura * 0.5f;
        var a = new Vector3(-metade, VaoDaBarreira + 0.025f, frente);
        var b = new Vector3(metade, a.y, frente);
        emissores = new[] {
            Trilho("Feixe de limite inferior", a, b, 0.05f),
            Trilho("Luz da lateral esquerda", a, a + Vector3.up * (altura - 0.07f), 0.032f),
            Trilho("Luz da lateral direita", b, b + Vector3.up * (altura - 0.07f), 0.032f)
        };
        AdicionarVolume(centro, new Vector3(largura - 0.07f, altura, ProfundidadeBarreira - 0.05f));
    }

    void MontarCaixasContinuas(float largura, float comprimento)
    {
        const float altura = 1.72f;
        const float tamanhoModulo = 2.6f;
        int blocos = Mathf.Max(2, Mathf.RoundToInt(comprimento / tamanhoModulo));
        float passoZ = comprimento / blocos;
        float profBloco = passoZ - 0.12f;

        Material matCorpo = Visual.MatMetal(CaixaEscura, 0.55f);
        Material matMoldura = Visual.MatMetal(MolduraAco, 0.80f);
        Material matAmbar = Visual.Mat(AmbarAlerta, true);
        Color azulGelo = new Color(0.28f, 0.82f, 1f);
        Material matAzul = Visual.Mat(azulGelo, true);

        // Chassi contínuo escuro interligando toda a parede.
        Visual.Forma(PrimitiveType.Cube, "NucleoParedeContinua", transform,
            new Vector3(0f, altura * 0.5f, 0f),
            new Vector3(largura * 0.84f, altura * 0.90f, comprimento - 0.06f), PretoObsidiana, raio: 0.02f)
            .GetComponent<Renderer>().sharedMaterial = Visual.MatMetal(PretoObsidiana, 0.5f);

        // Trilhos superiores longitudinais contínuos em aço + filete luminoso lateral discreto.
        float hx = largura * 0.47f;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Visual.Forma(PrimitiveType.Cube, "TrilhoTopoParede", transform,
                new Vector3(sx * hx, altura - 0.07f, 0f),
                new Vector3(0.11f, 0.14f, comprimento), MolduraAco, raio: 0.015f)
                .GetComponent<Renderer>().sharedMaterial = matMoldura;

            Visual.Forma(PrimitiveType.Cube, "TrilhoBaseParede", transform,
                new Vector3(sx * hx, 0.08f, 0f),
                new Vector3(0.12f, 0.16f, comprimento), MolduraAco, raio: 0.015f)
                .GetComponent<Renderer>().sharedMaterial = matMoldura;

            Visual.Forma(PrimitiveType.Cube, "FileteLateralParede", transform,
                new Vector3(sx * (largura * 0.505f), altura * 0.72f, 0f),
                new Vector3(0.022f, 0.042f, comprimento - 0.16f), azulGelo, true, raio: 0f)
                .GetComponent<Renderer>().sharedMaterial = matAzul;
        }

        // Placas blindadas segmentadas ao longo da parede.
        for (int i = 0; i < blocos; i++)
        {
            float zLocal = -comprimento * 0.5f + (i + 0.5f) * passoZ;
            Visual.Forma(PrimitiveType.Cube, "PainelBlindado", transform,
                new Vector3(0f, altura * 0.5f, zLocal),
                new Vector3(largura * 0.96f, altura * 0.84f, profBloco), CaixaEscura, raio: 0.03f)
                .GetComponent<Renderer>().sharedMaterial = matCorpo;

            // Costela estrutural entre os módulos.
            if (i < blocos - 1)
            {
                float zJunta = -comprimento * 0.5f + (i + 1) * passoZ;
                Visual.Forma(PrimitiveType.Cube, "NervuraParede", transform,
                    new Vector3(0f, altura * 0.5f, zJunta),
                    new Vector3(largura * 1.01f, altura * 0.96f, 0.10f), MolduraAco, raio: 0.015f)
                    .GetComponent<Renderer>().sharedMaterial = matMoldura;
            }
        }

        // Face frontal da parede contínua: moldura reforçada e faixas de alerta âmbar nítidas.
        float zFrente = -comprimento * 0.5f - 0.01f;
        Visual.Forma(PrimitiveType.Cube, "MolduraFrontalTopo", transform,
            new Vector3(0f, altura - 0.07f, zFrente),
            new Vector3(largura, 0.14f, 0.10f), MolduraAco, raio: 0.015f)
            .GetComponent<Renderer>().sharedMaterial = matMoldura;
        Visual.Forma(PrimitiveType.Cube, "MolduraFrontalBase", transform,
            new Vector3(0f, 0.08f, zFrente),
            new Vector3(largura, 0.16f, 0.10f), MolduraAco, raio: 0.015f)
            .GetComponent<Renderer>().sharedMaterial = matMoldura;

        for (int sy = 0; sy < 2; sy++)
        {
            float yBarra = sy == 0 ? altura * 0.78f : altura * 0.24f;
            Visual.Forma(PrimitiveType.Cube, "BarraAlertaFrontal", transform,
                new Vector3(0f, yBarra, zFrente - 0.045f),
                new Vector3(largura * 0.74f, 0.075f, 0.025f), AmbarAlerta, true, raio: 0f)
                .GetComponent<Renderer>().sharedMaterial = matAmbar;
        }

        // A hitbox acompanha a altura dos painéis e cobre as emendas das caixas.
        AdicionarVolume(altura * 0.5f,
            new Vector3(largura + 0.08f, altura, comprimento));
    }

    void MontarModuloCaixa(float zLocal, float largura, float altura, float profundidade, bool frenteCompleta,
        Material matCorpo, Material matMoldura, Material matAmbar)
    {
        var caixa = new GameObject("ModuloCaixa").transform;
        caixa.SetParent(transform, false);
        caixa.localPosition = new Vector3(0f, altura * 0.5f, zLocal);

        // Miolo escuro metálico recuado.
        Visual.Forma(PrimitiveType.Cube, "CorpoCaixa", caixa, Vector3.zero,
            new Vector3(largura * 0.92f, altura * 0.94f, profundidade * 0.94f), CaixaEscura, raio: 0.03f)
            .GetComponent<Renderer>().sharedMaterial = matCorpo;

        // Moldura externa em aço nos cantos e bordas horizontais.
        float hx = largura * 0.46f, hy = altura * 0.46f, hz = profundidade * 0.46f;
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
            Visual.Forma(PrimitiveType.Cube, "ColunaCaixa", caixa,
                new Vector3(sx * hx, 0f, sz * hz), new Vector3(0.14f, altura, 0.14f), MolduraAco, raio: 0.015f)
                .GetComponent<Renderer>().sharedMaterial = matMoldura;

        for (int sy = -1; sy <= 1; sy += 2)
        for (int sz = -1; sz <= 1; sz += 2)
            Visual.Forma(PrimitiveType.Cube, "VigaXCaixa", caixa,
                new Vector3(0f, sy * hy, sz * hz), new Vector3(largura, 0.14f, 0.14f), MolduraAco, raio: 0.015f)
                .GetComponent<Renderer>().sharedMaterial = matMoldura;

        for (int sy = -1; sy <= 1; sy += 2)
        for (int sx = -1; sx <= 1; sx += 2)
            Visual.Forma(PrimitiveType.Cube, "VigaZCaixa", caixa,
                new Vector3(sx * hx, sy * hy, 0f), new Vector3(0.14f, 0.14f, profundidade), MolduraAco, raio: 0.015f)
                .GetComponent<Renderer>().sharedMaterial = matMoldura;

        // Travessas em X nas duas laterais + filetes âmbar nos cantos.
        float diagLateral = Mathf.Sqrt(altura * altura * 0.58f + profundidade * profundidade * 0.58f);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                GameObject xSide = Visual.Forma(PrimitiveType.Cube, "XLateral", caixa,
                    new Vector3(sx * (largura * 0.46f), 0f, 0f),
                    new Vector3(0.06f, 0.11f, diagLateral), MolduraAco, raio: 0f);
                xSide.GetComponent<Renderer>().sharedMaterial = matMoldura;
                xSide.transform.localRotation = Quaternion.Euler(d * 42f, 0f, 0f);
            }
            Visual.Forma(PrimitiveType.Cube, "LuzCantoLateral", caixa,
                new Vector3(sx * (largura * 0.485f), -hy + 0.10f, -hz + 0.10f),
                new Vector3(0.025f, 0.14f, 0.05f), AmbarAlerta, true, raio: 0f)
                .GetComponent<Renderer>().sharedMaterial = matAmbar;
        }

        if (!frenteCompleta) return;

        // Face frontal da caixa: X em relevo e faixas de alerta preto/âmbar no topo e na base.
        float zFrente = -profundidade * 0.47f;
        float diagFrente = Mathf.Sqrt(largura * largura * 0.56f + altura * altura * 0.56f);
        for (int d = -1; d <= 1; d += 2)
        {
            GameObject xFront = Visual.Forma(PrimitiveType.Cube, "XFrontal", caixa,
                new Vector3(0f, 0f, zFrente),
                new Vector3(diagFrente, 0.11f, 0.05f), MolduraAco, raio: 0f);
            xFront.GetComponent<Renderer>().sharedMaterial = matMoldura;
            xFront.transform.localRotation = Quaternion.Euler(0f, 0f, d * 43f);
        }

        const int listras = 4;
        float larguraFaixaAlerta = largura * 0.72f;
        float passoListra = larguraFaixaAlerta / listras;
        for (int sy = -1; sy <= 1; sy += 2)
        {
            float yFaixa = sy * (hy - 0.13f);
            for (int k = 0; k < listras; k++)
            {
                float xListra = -larguraFaixaAlerta * 0.5f + (k + 0.5f) * passoListra;
                GameObject listra = Visual.Forma(PrimitiveType.Cube, "ListraAlerta", caixa,
                    new Vector3(xListra, yFaixa, zFrente - 0.02f),
                    new Vector3(passoListra * 0.52f, 0.085f, 0.025f), AmbarAlerta, true, raio: 0f);
                listra.GetComponent<Renderer>().sharedMaterial = matAmbar;
                listra.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            }
        }
    }

    void MontarFaixasDeAviso(float largura)
    {
        for (int i = -1; i <= 1; i++)
        {
            var aviso = Visual.Forma(PrimitiveType.Cube, "Marca de alerta no piso", transform,
                new Vector3(i * largura * 0.22f, 0.024f, -0.94f), new Vector3(0.12f, 0.01f, 0.38f),
                cor * (modoPreto ? 0.55f : 0.75f), brilhante: !modoPreto, raio: 0f);
            aviso.transform.localRotation = Quaternion.Euler(0f, 32f, 0f);
        }
    }

    Renderer Trilho(string nome, Vector3 a, Vector3 b, float espessura)
    {
        var aresta = Visual.Forma(PrimitiveType.Cube, nome, transform, (a + b) * 0.5f,
            new Vector3(espessura, espessura, (a - b).magnitude), cor, brilhante: !modoPreto, raio: 0f);
        if (modoPreto)
            aresta.GetComponent<Renderer>().sharedMaterial = Visual.MatMetal(cor, 0.4f);
        aresta.transform.localRotation = Quaternion.LookRotation(b - a,
            Mathf.Abs((b - a).normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
        return aresta.GetComponent<Renderer>();
    }

    void AdicionarVolume(float altura, Vector3 tamanho)
    {
        BoxCollider caixa = gameObject.AddComponent<BoxCollider>();
        caixa.center = Vector3.up * altura;
        caixa.size = tamanho;
        caixa.isTrigger = true;
        Bounds local = new Bounds(caixa.center, caixa.size);
        if (volumes.Count == 0) envelope = local;
        else envelope.Encapsulate(local);
        volumes.Add(caixa);
    }

    void CriarFaiscas(float altura)
    {
        var efeito = new GameObject("Faíscas de energia");
        efeito.transform.SetParent(transform, false);
        efeito.transform.localPosition = new Vector3(0f, altura, -0.42f);
        faiscas = efeito.AddComponent<ParticleSystem>();
        faiscas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var principal = faiscas.main;
        principal.playOnAwake = false;
        principal.loop = false;
        principal.duration = 0.35f;
        principal.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.29f);
        principal.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.1f);
        principal.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.095f);
        principal.maxParticles = 18;
        var emissao = faiscas.emission;
        emissao.enabled = false;
        var forma = faiscas.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.12f;
        var render = efeito.GetComponent<ParticleSystemRenderer>();
        Shader shader = Resources.Load<Shader>("Space/ShootingStar");
        if (materialFaiscas == null && shader != null) materialFaiscas = new Material(shader);
        if (materialFaiscas != null) render.sharedMaterial = materialFaiscas;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;
    }

    public void Sinalizar(bool passou)
    {
        passagemLimpa = passou;
        pulsoAte = Time.time + 0.33f;
        if (!faiscas.isPlaying) faiscas.Play();
        faiscas.Emit(new ParticleSystem.EmitParams { startColor = passou ? new Color(1f, 0.77f, 0.3f) : Vermelho },
            passou ? 7 : 16);
    }

    void LateUpdate()
    {
        if (emissores == null || modoPreto) return;
        float pulso = Mathf.Clamp01((pulsoAte - Time.time) / 0.33f);
        float brilho = 1.5f + Mathf.Sin(Time.time * 5f + transform.position.z * 0.2f) * 0.35f;
        Color tom = Color.Lerp(cor, passagemLimpa ? Color.yellow : Color.red, pulso);
        propriedades.SetColor("_EmissionColor", tom * (brilho + pulso * 2f));
        foreach (Renderer emissor in emissores) emissor.SetPropertyBlock(propriedades);
    }

    public bool Intersecta(Bounds anterior, Bounds atual)
    {
        foreach (BoxCollider caixa in volumes)
        {
            var alvo = new Bounds(transform.position + caixa.center, caixa.size);
            if (TrackItem.CruzouCaixa(anterior, atual, alvo)) return true;
        }
        return false;
    }

    static Vector3[] Cantos(float largura, float profundidade)
    {
        float x = largura * 0.5f, z = profundidade * 0.5f;
        return new[] { new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z),
            new Vector3(x, 0f, z), new Vector3(-x, 0f, z) };
    }

    static Mesh CriarMalhaPiramide()
    {
        var cantos = Cantos(1f, 1f);
        var vertices = new Vector3[12];
        var uv = new Vector2[12];
        var indices = new int[12];
        for (int i = 0; i < 4; i++)
        {
            int vertice = i * 3;
            vertices[vertice] = cantos[i];
            vertices[vertice + 1] = Vector3.up;
            vertices[vertice + 2] = cantos[(i + 1) % 4];
            uv[vertice + 1] = new Vector2(0.5f, 1f);
            uv[vertice + 2] = Vector2.right;
            for (int j = 0; j < 3; j++) indices[vertice + j] = vertice + j;
        }
        var mesh = new Mesh { name = "Pirâmide de liga estelar" };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = indices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
