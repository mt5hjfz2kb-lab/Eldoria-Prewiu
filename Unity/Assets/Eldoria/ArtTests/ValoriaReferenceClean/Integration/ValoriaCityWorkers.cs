using System;
using UnityEngine;
using Eldoria.Experimentos.ValoriaModular25D;

namespace Eldoria.ReferenceClean
{
    internal sealed class ValoriaCityWorkers : MonoBehaviour
    {
        sealed class Citizen
        {
            public SpriteRenderer body;
            public Vector2[] path;
            public int step;
            public Vector2 foot;
            public float wait, time;
            public bool away;
        }

        readonly Citizen[] citizens = new Citizen[5];
        readonly Sprite[] poses = new Sprite[14];
        Func<Vector2,Vector3> ground;
        Camera cityCamera;
        SpriteRenderer sawyer;
        ValoriaUrbanPlan urban;
        Vector2[] keepRoute, posternRoute;
        bool postern;
        float sawing, scale;
        Texture2D walking, standing;

        public void Initialize(ValoriaUrbanPlan plan, Func<Vector2,Vector3> project, Camera camera, float metres)
        {
            ground=project; cityCamera=camera; urban=plan; scale=metres;
            keepRoute=plan.ReturnWalk(plan.Keep);
            posternRoute=plan.PosternWalk();
            var routes=new[]{keepRoute,plan.ReturnWalk(plan.Mill),plan.ReturnWalk(plan.Barracks),
                plan.ReturnWalk(plan.Granary),plan.ReturnWalk(plan.Quarry)};
            string[] names={"Castle courier","Sawmill courier","Garrison relief","Granary carrier","Quarry hauler"};
            float[] delays={0,1.8f,.8f,2.3f,1.35f};
            walking=Resources.Load<Texture2D>("ValoriaCityDistricts/ActorAtlas");
            standing=Resources.Load<Texture2D>("ValoriaCityDistricts/IdleAtlas");
            if (!walking || walking.width!=896 || walking.height!=672 || !standing || standing.width!=448 || standing.height!=224)
                throw new InvalidOperationException("Missing original city worker poses");
            for(int i=0;i<citizens.Length;i++)
            {
                var route=routes[i];
                var actor=new Citizen {body=Actor(names[i],.55f),path=route,foot=route[0],
                    wait=delays[i],away=route[1].y>route[0].y};
                actor.body.transform.position=ground(actor.foot);
                actor.body.flipX=route[1].x<route[0].x;
                actor.body.sprite=Pose(actor.away?13:12);
                citizens[i]=actor;
            }
            sawyer=Actor("Sawmill carpenter",.81f);
            sawyer.transform.position=ground(plan.MillBench);
            sawyer.sprite=Pose(8);
        }

        SpriteRenderer Actor(string name,float size)
        {
            var entity=new GameObject(name);
            entity.transform.SetParent(transform,false);
            entity.transform.rotation=cityCamera.transform.rotation;
            entity.transform.localScale=Vector3.one*(scale*size);
            var visual=entity.AddComponent<SpriteRenderer>();
            visual.spriteSortPoint=SpriteSortPoint.Pivot;
            return visual;
        }

        Sprite Pose(int i)
        {
            if(poses[i]) return poses[i];
            bool idle=i>=12;
            var rect=idle ? new Rect((i-12)*224,0,224,224) : new Rect((i%4)*224,672-(i/4+1)*224,224,224);
            poses[i]=Sprite.Create(idle?standing:walking,rect,new Vector2(.5f,i>=8&&!idle?.06f:.075f),
                i>=8&&!idle?256f:200f,0,SpriteMeshType.FullRect);
            return poses[i];
        }

        public void Apply(int tier,int yards)
        {
            postern=tier>=5;
            for(int i=0;i<citizens.Length;i++) citizens[i].body.gameObject.SetActive(i<2 || (yards&(1<<i))!=0);
            sawyer.gameObject.SetActive((yards&2)!=0);
        }

        void LateUpdate()
        {
            if (!sawyer) return;
            float dt=Time.deltaTime;
            foreach(var actor in citizens)
            {
                if(!actor.body.gameObject.activeSelf) continue;
                actor.body.transform.rotation=cityCamera.transform.rotation;
                if(actor.wait>0) {actor.wait-=dt;continue;}
                Vector2 goal=actor.path[(actor.step+1)%actor.path.Length];
                Vector2 next=Vector2.MoveTowards(actor.foot,goal,.75f*dt);
                Vector3 world=ground(next);
                Vector2 direction=goal-actor.foot;
                if(direction.sqrMagnitude>.00001f)
                {
                    Vector3 stride=world-actor.body.transform.position;
                    float horizontal=Vector3.Dot(cityCamera.transform.right,stride);
                    if(Mathf.Abs(horizontal)>.0001f)actor.body.flipX=horizontal<0;
                    if(Mathf.Abs(direction.y)>.03f)actor.away=direction.y>0;
                }
                actor.time+=Vector2.Distance(next,actor.foot)/.75f;
                actor.foot=next;
                if((next-goal).sqrMagnitude<.005f)
                {
                    actor.step=(actor.step+1)%actor.path.Length;
                    if(actor==citizens[0]&&actor.step==0)actor.path=postern?posternRoute:keepRoute;
                    actor.wait=.45f;actor.body.sprite=Pose(actor.away?13:12);
                }
                else
                {
                    actor.body.sprite=Pose((actor.away?4:0)+Mathf.FloorToInt(actor.time*6)%4);
                    world+=cityCamera.transform.up*(Mathf.Abs(Mathf.Sin(actor.time*6*Mathf.PI))*.008f*scale);
                }
                actor.body.transform.position=world;
            }
            if(!sawyer.gameObject.activeSelf)return;
            sawing+=dt*1.07f;
            float stroke=Mathf.Sin(sawing*2*Mathf.PI);
            sawyer.sprite=Pose(8+Mathf.FloorToInt(sawing*4)%4);
            sawyer.transform.rotation=cityCamera.transform.rotation;
            sawyer.transform.position=ground(urban.MillBench)+scale*(cityCamera.transform.right*(stroke*.018f)
                +cityCamera.transform.up*(Mathf.Max(0,stroke)*.008f));
        }

        void OnDestroy() {foreach(var pose in poses) if(pose) Destroy(pose);}
    }
}
