using UnityEngine;
using UnityEngine.UI;

namespace Bulldozer.UI
{
    // Cosmetic celebration burst for reward screens. A fixed piece array drawn as one canvas mesh:
    // no GameObjects, tweens or allocations per burst. Put it on its own nested Canvas so its
    // per-frame mesh rebuild does not rebatch the HUD. Assign pieceSprite to replace the placeholder quads.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class QuarryConfetti : MaskableGraphic
    {
        public const int PieceLimit=96;
        [Tooltip("Optional artwork for every piece; placeholder quads use the shared white texture.")]
        public Sprite pieceSprite;
        [Range(8,PieceLimit)] public int pieces=56;
        public float duration=2.8f,gravity=1100,fallSpeed=240;
        public Color[] palette={new Color(1f,.78f,.18f),new Color(.38f,.86f,.42f),new Color(.32f,.72f,1f),new Color(1f,.43f,.33f),new Color(1f,.96f,.86f)};

        struct Piece{public Vector2 position,velocity;public float angle,spin,flip,phase,size;public Color32 color;}
        readonly Piece[] buffer=new Piece[PieceLimit];
        int count;
        float age;
        public bool IsPlaying=>count>0;
        public int BurstsPlayed{get;private set;}
        public int LivePieces=>count;
        public override Texture mainTexture=>pieceSprite?pieceSprite.texture:s_WhiteTexture;

        protected override void Awake(){base.Awake();raycastTarget=false;}

        // Two cannons from the lower screen corners, aimed up and inward.
        public void Play()
        {
            if(!isActiveAndEnabled)return;
            Rect area=rectTransform.rect;count=Mathf.Clamp(pieces,8,PieceLimit);age=0;BurstsPlayed++;
            for(int i=0;i<count;i++)
            {
                bool left=(i&1)==0;
                float degrees=Random.Range(58f,82f);float speed=Random.Range(.95f,1.45f)*area.height;
                var direction=new Vector2(Mathf.Cos(degrees*Mathf.Deg2Rad)*(left?1:-1),Mathf.Sin(degrees*Mathf.Deg2Rad));
                buffer[i]=new Piece{
                    position=new Vector2(left?area.xMin+20:area.xMax-20,area.yMin+area.height*.18f),
                    velocity=direction*speed,angle=Random.Range(0,360f),spin=Random.Range(-540f,540f),
                    flip=Random.Range(5f,11f),phase=Random.Range(0,6.3f),size=Random.Range(9f,16f),
                    color=palette!=null&&palette.Length>0?(Color32)palette[i%palette.Length]:(Color32)Color.white};
            }
            SetVerticesDirty();
        }

        public void Stop(){if(count==0)return;count=0;SetVerticesDirty();}

        void LateUpdate()
        {
            if(count==0)return;
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);age+=dt;
            if(age>=duration){Stop();return;}
            float drag=Mathf.Max(0,1-1.6f*dt);
            for(int i=0;i<count;i++)
            {
                var p=buffer[i];
                p.velocity.x*=drag;p.velocity.y=Mathf.Max(p.velocity.y*drag-gravity*dt,-fallSpeed);
                // Sideways flutter once the piece is falling, like paper.
                float sway=p.velocity.y<0?Mathf.Sin(age*p.flip*.6f+p.phase)*60:0;
                p.position+=new Vector2(p.velocity.x+sway,p.velocity.y)*dt;p.angle+=p.spin*dt;buffer[i]=p;
            }
            SetVerticesDirty();
        }

        protected override void OnDisable(){count=0;age=0;base.OnDisable();}

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(count==0)return;
            Vector4 uv=pieceSprite?UnityEngine.Sprites.DataUtility.GetOuterUV(pieceSprite):new Vector4(0,0,1,1);
            float fade=Mathf.Clamp01((duration-age)/.6f);
            for(int i=0;i<count;i++)
            {
                var p=buffer[i];var c=p.color;c.a=(byte)(c.a*fade*color.a);
                float radians=p.angle*Mathf.Deg2Rad;
                // Width shrinks with a cosine to fake the piece flipping over.
                var right=new Vector2(Mathf.Cos(radians),Mathf.Sin(radians))*(p.size*.5f*Mathf.Abs(Mathf.Cos(age*p.flip+p.phase)));
                var up=new Vector2(-Mathf.Sin(radians),Mathf.Cos(radians))*(p.size*.32f);
                int n=vh.currentVertCount;
                vh.AddVert(p.position-right-up,c,new Vector2(uv.x,uv.y));
                vh.AddVert(p.position-right+up,c,new Vector2(uv.x,uv.w));
                vh.AddVert(p.position+right+up,c,new Vector2(uv.z,uv.w));
                vh.AddVert(p.position+right-up,c,new Vector2(uv.z,uv.y));
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n+2,n+3,n);
            }
        }
    }
}
