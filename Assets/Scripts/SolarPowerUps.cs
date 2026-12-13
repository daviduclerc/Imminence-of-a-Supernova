using UnityEngine;

public enum PoderSolar { Escudo, Dobro, Ima, Portal }

// Efeitos visuais independentes do material e da colisão do Sol.
public sealed class SolarPowerUps : MonoBehaviour
{
    const float InclinacaoOrbitaEscudo = 82f;
    const float InclinacaoTelaEscudo = 8f;
    static readonly Color CorEscudoEfeito = new Color(0.32f, 0.55f, 0.68f);
    PlayerController jogador;
    Transform[] efeitos = new Transform[3];
    Transform esferaOrbitalEscudo;
    public static Color Cor(PoderSolar p) =>
        p == PoderSolar.Escudo ? new Color(0.82f, 0.95f, 1f) :
        p == PoderSolar.Dobro ? new Color(1f, 0.7f, 0.12f) :
        p == PoderSolar.Ima ? new Color(0.72f, 0.25f, 1f) :
        new Color(0.16f, 1f, 0.80f);

    public static string Nome(PoderSolar p) =>
        p == PoderSolar.Escudo ? "ESCUDO" :
        p == PoderSolar.Dobro ? "2X PONTOS" :
        p == PoderSolar.Ima ? "IMÃ" :
        "FENDA QUASAR";
    void Start()
    {
        jogador = GetComponent<PlayerController>();
        for(int i=0;i<3;i++) { efeitos[i] = CriarEfeito((PoderSolar)i, transform); efeitos[i].gameObject.SetActive(false); }
        esferaOrbitalEscudo = CriarEsferaOrbital(efeitos[(int)PoderSolar.Escudo]);
    }
    void LateUpdate()
    {
        var jogo = GameManager.Instancia;
        if (jogo == null || jogador == null) return;
        Transform sol = jogador.VisualSolar;
        float raio = 0.45f;
        if (sol != null) {
            Transform foto = sol.Find("Fotosfera");
            if (foto != null && foto.TryGetComponent(out Renderer r)) raio = Mathf.Max(0.2f, r.bounds.extents.magnitude / 1.732f);
        }
        for(int i=0;i<3;i++) {
            if(efeitos[i] == null) continue;
            // O 2x continua funcional, mas não precisa de um efeito ao redor do Sol.
            bool ativo = i != (int)PoderSolar.Dobro && !jogo.EmResultado && jogo.RestantePoder((PoderSolar)i)>0;
            efeitos[i].gameObject.SetActive(ativo);
            if (!ativo) continue;
            efeitos[i].position = sol != null ? sol.position : jogador.transform.position;
            efeitos[i].rotation = i == (int)PoderSolar.Escudo
                ? Quaternion.identity
                : Quaternion.Euler(0f, 0f, Mathf.Sin(jogo.TempoDeJogo * 1.6f) * 4f);
            float pulsoIma = i == (int)PoderSolar.Ima ? 1f + Mathf.Sin(jogo.TempoDeJogo * 2.4f) * 0.035f : 1f;
            efeitos[i].localScale = Vector3.one * Mathf.Max(0.4f, raio * (i==0?1.25f:1.35f)) * pulsoIma;
        }
        if (esferaOrbitalEscudo != null)
        {
            float angulo = jogo.TempoDeJogo * 2.8f;
            esferaOrbitalEscudo.localPosition = RotacaoOrbitaEscudo() *
                new Vector3(Mathf.Cos(angulo), Mathf.Sin(angulo), 0f);
        }
    }
    static Quaternion RotacaoOrbitaEscudo()
    {
        // Inclina a borda direita para cima na tela e mantém a órbita junto ao Sol.
        return Quaternion.AngleAxis(InclinacaoTelaEscudo, Vector3.forward) *
            Quaternion.AngleAxis(InclinacaoOrbitaEscudo, Vector3.right);
    }
    static Transform Raiz(string nome, Transform pai) { var t = new GameObject(nome).transform; t.SetParent(pai,false); return t; }
    static void Linha(Transform pai, Color cor, Vector3[] pontos, float largura, bool loop=false)
    {
        var l = Raiz("Energia",pai).gameObject.AddComponent<LineRenderer>();
        l.useWorldSpace=false; l.loop=loop; l.positionCount=pontos.Length; l.SetPositions(pontos);
        l.widthMultiplier=largura; l.sharedMaterial=Visual.Mat(cor,true); l.numCapVertices=3; l.numCornerVertices=3;
    }
    static void Anel(Transform pai, Color cor, Quaternion rot, float raio, float largura, int lados=48)
    {
        var a=new Vector3[lados]; for(int i=0;i<lados;i++){float t=2*Mathf.PI*i/lados; a[i]=rot*new Vector3(Mathf.Cos(t)*raio,Mathf.Sin(t)*raio,0);}
        Linha(pai,cor,a,largura,true);
    }
    static Transform CriarEsferaOrbital(Transform pai)
    {
        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.name = "Esfera_Orbital_Escudo";
        esfera.transform.SetParent(pai, false);
        esfera.transform.localScale = Vector3.one * 0.12f;
        Destroy(esfera.GetComponent<Collider>());
        esfera.GetComponent<Renderer>().sharedMaterial = Visual.Mat(CorEscudoEfeito, true);
        return esfera.transform;
    }
    static void Arco(Transform pai, Color cor, Vector2 centro, float raio, float inicioGraus, float fimGraus, float largura)
    {
        const int passos = 16;
        var pontos = new Vector3[passos + 1];
        for (int i = 0; i <= passos; i++)
        {
            float angulo = Mathf.Lerp(inicioGraus, fimGraus, i / (float)passos) * Mathf.Deg2Rad;
            pontos[i] = new Vector3(centro.x + Mathf.Cos(angulo) * raio, centro.y + Mathf.Sin(angulo) * raio, 0f);
        }
        Linha(pai, cor, pontos, largura);
    }
    static Transform CriarEfeito(PoderSolar p, Transform pai)
    {
        var t=Raiz(Nome(p),pai); Color c=p==PoderSolar.Escudo ? CorEscudoEfeito : Cor(p);
        if(p==PoderSolar.Escudo) {
            Anel(t,c,RotacaoOrbitaEscudo(),1f,0.03f,64);
        } else if(p==PoderSolar.Ima) {
            // Dois pequenos arcos laterais dão uma indicação magnética sutil.
            Arco(t,new Color(c.r,c.g,c.b,0.82f),new Vector2(-0.76f,0f),0.34f,110f,250f,0.025f);
            Arco(t,new Color(c.r,c.g,c.b,0.82f),new Vector2(0.76f,0f),0.34f,-70f,70f,0.025f);
        }
        return t;
    }
    public static GameObject CriarColetavel(Transform pai, Vector3 pos, PoderSolar p)
    {
        var t=Raiz("PowerUp_"+p,pai); t.position=pos; Color c=Cor(p);
        if (p == PoderSolar.Portal)
        {
            Color magenta = new Color(1f, 0.24f, 0.84f);
            // Moldura octogonal externa + losango dimensional inclinado + 3 trilhas internas representando a fase de 3 linhas.
            Anel(t, c, Quaternion.identity, 0.58f, 0.06f, 8);
            Anel(t, magenta, Quaternion.Euler(0f, 32f, 45f), 0.43f, 0.048f, 4);
            Anel(t, magenta, Quaternion.Euler(0f, -32f, 45f), 0.43f, 0.048f, 4);
            Linha(t, Color.white, new[] { new Vector3(-0.15f, -0.20f, 0f), new Vector3(-0.15f, 0.20f, 0f) }, 0.048f);
            Linha(t, c, new[] { new Vector3(0f, -0.26f, 0f), new Vector3(0f, 0.26f, 0f) }, 0.058f);
            Linha(t, Color.white, new[] { new Vector3(0.15f, -0.20f, 0f), new Vector3(0.15f, 0.20f, 0f) }, 0.048f);
            var nucleo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nucleo.name = "Nucleo_Portal_Quasar";
            nucleo.transform.SetParent(t, false);
            nucleo.transform.localScale = Vector3.one * 0.16f;
            Destroy(nucleo.GetComponent<Collider>());
            nucleo.GetComponent<Renderer>().sharedMaterial = Visual.Mat(magenta, true);
            return t.gameObject;
        }
        Visual.Forma(PrimitiveType.Sphere, "Esfera", t, Vector3.zero,
            Vector3.one * 0.94f, c * 0.42f);
        var simbolo = Raiz("Símbolo", t);
        simbolo.localPosition = Vector3.back * 0.48f;
        // Símbolos geométricos 3D, sem depender de fontes ou texturas externas.
        if(p==PoderSolar.Escudo) Linha(simbolo,c,new[]{new Vector3(-.29f,.23f,0),new Vector3(0,.32f,0),new Vector3(.29f,.23f,0),new Vector3(.24f,-.12f,0),new Vector3(0,-.34f,0),new Vector3(-.24f,-.12f,0)},.075f,true);
        else if(p==PoderSolar.Dobro) {
            Linha(simbolo,c,new[]{new Vector3(-.33f,.2f,0),new Vector3(-.13f,.2f,0),new Vector3(-.1f,.06f,0),new Vector3(-.33f,-.2f,0),new Vector3(-.1f,-.2f,0)},.065f);
            Linha(simbolo,c,new[]{new Vector3(.02f,.2f,0),new Vector3(.32f,-.2f,0)},.065f); Linha(simbolo,c,new[]{new Vector3(.32f,.2f,0),new Vector3(.02f,-.2f,0)},.065f);
        } else {
            var a=new Vector3[19]; a[0]=new Vector3(-.25f,.26f,0); a[18]=new Vector3(.25f,.26f,0); for(int i=0;i<17;i++){float q=Mathf.PI+i*Mathf.PI/16; a[i+1]=new Vector3(.25f*Mathf.Cos(q),.25f*Mathf.Sin(q),0);} Linha(simbolo,c,a,.11f);
            Linha(simbolo,Color.white,new[]{new Vector3(-.25f,.14f,0),a[0]},.12f); Linha(simbolo,Color.white,new[]{new Vector3(.25f,.14f,0),a[18]},.12f);
        }
        return t.gameObject;
    }
}
