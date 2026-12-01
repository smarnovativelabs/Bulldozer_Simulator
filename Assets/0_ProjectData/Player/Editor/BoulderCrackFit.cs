using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Bulldozer.Player.Editor
{
    // The shared fracture-crack meshes are drawn on the faces of a unit box. On round boulders and the
    // irregular ground/wall rocks those faces sit away from the surface, so the cracks floated near the
    // ground. This builds three crack stages per non-box rock mesh by casting the same branching pattern
    // onto the real surface (ray vs. triangles) and swaps them into each rock's existing crack renderers.
    public static class BoulderCrackFit
    {
        const string Root="Assets/0_ProjectData/Player/Production/";
        const string BoxMesh="TexturedOre";

        [MenuItem("Bulldozer/Fit Rock Cracks To Surface")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying){Debug.LogError("Edit mode required.");return;}
            var rocks=Object.FindObjectsByType<MineableRock>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var built=new Dictionary<Mesh,Mesh[]>();int fitted=0;
            foreach(var rock in rocks)
            {
                if(!rock.cracks||!rock.rockRenderer)continue;
                var source=rock.rockRenderer.GetComponent<MeshFilter>()?.sharedMesh;
                if(!source||source.name==BoxMesh)continue;
                if(!built.TryGetValue(source,out var stages)){stages=Build(source);built[source]=stages;}
                var filters=rock.cracks.GetComponentsInChildren<MeshFilter>(true);
                for(int i=0;i<filters.Length&&i<stages.Length;i++){Undo.RecordObject(filters[i],"Fit rock cracks");filters[i].sharedMesh=stages[i];EditorUtility.SetDirty(filters[i]);}
                fitted++;
            }
            AssetDatabase.SaveAssets();
            if(rocks.Length>0)EditorSceneManager.MarkSceneDirty(rocks[0].gameObject.scene);
            Debug.Log("Fitted surface cracks on "+fitted+" rocks using "+built.Count+" meshes: "+string.Join(", ",built.Keys.Select(m=>m.name)));
        }

        static Mesh[] Build(Mesh source)
        {
            var vertices=source.vertices;var triangles=source.triangles;var bounds=source.bounds;
            var result=new Mesh[3];
            for(int stage=0;stage<3;stage++)
            {
                var verts=new List<Vector3>();var tris=new List<int>();
                // Top, front, right, left, back: the faces the gameplay camera can see.
                for(int face=0;face<5;face++)for(int branch=0;branch<2;branch++)
                {
                    float angle=(stage*2+branch)*Mathf.PI/3+.14f*face;
                    // Side cracks start a little above the middle so they stay on the visible upper body.
                    var start=face==0?new Vector2(.03f,-.02f):new Vector2(.03f,.12f);
                    var end=start+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(face==0?.42f:.34f);
                    var points=new List<(Vector3 point,Vector3 normal)>(4);
                    for(int j=0;j<=3;j++)
                    {
                        var p=Vector2.Lerp(start,end,j/3f);
                        if(j>0&&j<3)p+=new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle))*(j%2==0?-.06f:.06f);
                        if(Cast(Direction(face,p,bounds),bounds,vertices,triangles,out var hit,out var normal))points.Add((hit,normal));
                        else break;
                    }
                    for(int j=1;j<points.Count;j++)
                    {
                        var a=points[j-1];var b=points[j];var segment=b.point-a.point;if(segment.sqrMagnitude<1e-6f)continue;
                        float width=(.016f+stage*.004f)*(1-j*.15f)*Mathf.Max(bounds.size.x,bounds.size.z);
                        var sideA=Vector3.Cross(a.normal,segment).normalized*width;var sideB=Vector3.Cross(b.normal,segment).normalized*width*.65f;
                        // Lift just above the surface so the dark crack never z-fights with the rock.
                        var liftA=a.normal*.012f;var liftB=b.normal*.012f;int n=verts.Count;
                        verts.Add(a.point-sideA+liftA);verts.Add(a.point+sideA+liftA);verts.Add(b.point+sideB+liftB);verts.Add(b.point-sideB+liftB);
                        var outward=(a.normal+b.normal).normalized;
                        bool forward=Vector3.Dot(Vector3.Cross(verts[n+1]-verts[n],verts[n+2]-verts[n]),outward)>0;
                        tris.AddRange(forward?new[]{n,n+1,n+2,n,n+2,n+3}:new[]{n+2,n+1,n,n+3,n+2,n});
                    }
                }
                string path=Root+"FractureCracks_"+source.name+"_"+stage+".asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!mesh){mesh=new Mesh{name="Surface Fracture "+source.name+" "+stage};AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
                mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                result[stage]=mesh;
            }
            return result;
        }

        // Same face layout as the box cracks, expressed as a direction from the mesh centre.
        static Vector3 Direction(int face,Vector2 p,Bounds b)
        {
            Vector3 v=face==0?new Vector3(p.x,.5f,p.y):face==1?new Vector3(p.x,p.y,-.5f):face==2?new Vector3(.5f,p.y,p.x):face==3?new Vector3(-.5f,p.y,p.x):new Vector3(p.x,p.y,.5f);
            return Vector3.Scale(v,b.size);
        }

        // Ray from outside the bounds toward the centre; nearest triangle hit is the visible surface.
        static bool Cast(Vector3 direction,Bounds b,Vector3[] v,int[] t,out Vector3 hit,out Vector3 normal)
        {
            var dir=direction.normalized;var origin=b.center+dir*(b.extents.magnitude*3);var ray=-dir;
            float best=float.MaxValue;hit=normal=Vector3.zero;
            for(int i=0;i<t.Length;i+=3)
            {
                Vector3 a=v[t[i]],c=v[t[i+1]],d=v[t[i+2]];
                Vector3 e1=c-a,e2=d-a,pv=Vector3.Cross(ray,e2);float det=Vector3.Dot(e1,pv);if(Mathf.Abs(det)<1e-7f)continue;
                float inv=1/det;var tv=origin-a;float u=Vector3.Dot(tv,pv)*inv;if(u<0||u>1)continue;
                var qv=Vector3.Cross(tv,e1);float w=Vector3.Dot(ray,qv)*inv;if(w<0||u+w>1)continue;
                float dist=Vector3.Dot(e2,qv)*inv;if(dist<=0||dist>=best)continue;
                best=dist;hit=origin+ray*dist;normal=Vector3.Cross(e1,e2).normalized;if(Vector3.Dot(normal,dir)<0)normal=-normal;
            }
            return best<float.MaxValue;
        }
    }
}
