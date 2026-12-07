using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static XiuXian.Core.ImmortalArtKit;

namespace XiuXian.Core
{
    /// <summary>Isolated, non-persistent art review. Never sends requests or changes player saves.</summary>
    public sealed partial class ImmortalUIArtPreview : MonoBehaviour
    {
        public static readonly string[] PageNames = { "登录", "大厅", "角色", "修炼", "装备", "背包", "天赋", "魂玉", "秘境战斗", "任务", "宗门", "活动", "福利", "伙伴", "排行", "仙府", "设置" };
        public int CurrentPage { get; private set; }
        private RectTransform _design, _body;
        private Color _accent, _ink;
        private TMP_Text _feedback;
        private int _selection, _tab;
        private bool _female;
        private float _volume = .7f;
        private GameObject _modal;
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString(value, out var c); return c; }
        public static ImmortalUIArtPreview Open()
        {
            var existing = FindObjectOfType<ImmortalUIArtPreview>();
            if (existing != null) return existing;
            var preview = CreateCanvas();
            preview.ShowPage(1);
            return preview;
        }

        private static ImmortalUIArtPreview CreateCanvas()
        {
            var go = new GameObject("Immortal V3 Art Preview", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600,900); scaler.matchWidthOrHeight = .5f;
            return go.AddComponent<ImmortalUIArtPreview>();
        }
        private void Update() { if (UnityEngine.Input.GetKeyDown(KeyCode.Escape)) { if (_modal != null) Destroy(_modal); else ShowPage(1); } }
        public void ShowPage(int index)
        {
            if(Live && !_service.Authenticated && index!=0)index=0; CurrentPage = Mathf.Clamp(index,0,PageNames.Length-1); _selection=0; _tab=0; Build();
        }
        private void Build()
        {
            if (_design != null) { _design.gameObject.SetActive(false); Destroy(_design.gameObject); }
            _modal=null; Palette();
            _design=Rect(transform,"ArtPage_"+CurrentPage,0,0,1600,900); _design.gameObject.AddComponent<FeaturePageFit>();
            Background(_design,Art(),_ink);
            Box(_design,"Atmosphere",0,0,1600,900,new Color(.02f,.04f,.04f,.12f));
            ImmortalArtKit.Art(_design,"controls","tab_inactive",24,15,430,85,false);
            var back=Button(_design,"Back","",30,32,68,56,Color.clear,()=>ShowPage(1));
            ImmortalArtKit.Art(back.transform,"hud","back",8,3,50,50);
            Text(_design,"Title",PageNames[CurrentPage],110,23,300,60,40);
            ImmortalArtKit.Art(_design,"controls","button_jade",1015,20,555,65,false); Text(_design,"Currency",Live?"账号 · "+_service.Account:"灵石 12,800     仙玉 680",1050,30,500,50,26);
            _body=Rect(_design,"Content",135,130,1330,670);
            if(Live)BuildLivePage();
            else switch(CurrentPage)
            {
                case 0: Login();break; case 1: Lobby();break; case 2: Character();break;
                case 3: Cultivation();break;case 4: Equipment();break;case 5: Inventory();break;
                case 6: Talents();break;case 7: SoulJade();break;case 8: Battle();break;
                case 9: Tasks();break;case 10: Sect();break;case 11: Events();break;
                case 12: Gifts();break;case 13: Partners();break;case 14: Ranking();break;
                case 15: Estate();break;case 16: Settings();break;
            }
            _feedback=Text(_design,"Feedback",Live?_service.Status:"美术交互预览 · 示例数据",32,858,1100,32,18);
            Button(_design,"Catalog","界面目录",1190,840,180,48,Color.white,OpenCatalog);
            Button(_design,"ClosePreview",Live?"返回登录":"退出预览",1390,840,180,48,Color.white,()=>{if(Live)ShowPage(0);else Destroy(gameObject);});
        }
        private static Color Alpha(Color c,float a){c.a=a;return c;}
        private void Palette()
        {
            string accent="#A8CFFF",ink="#111C35";
            switch(CurrentPage)
            {
                case 3:case 4:case 5:accent="#F6C679";ink="#302018";break;
                case 9:case 10:case 15:accent="#A4DFC0";ink="#102E27";break;
                case 11:case 12:accent="#FFD19C";ink="#431D25";break;
                case 6:case 7:case 13:accent="#D8B8FF";ink="#271B3D";break;
                case 14:accent="#E9D69D";ink="#1C2738";break;
            }
            _accent=Hex(accent);_ink=Hex(ink);
        }
        private string Art()
        {
            string[] names={"login","daylight","daylight","amber","amber","treasury","stars","stars","battle","treasury","jade","festival","festival","daylight","stars","jade","treasury"};
            return "UI/ImmortalV3/Backgrounds/"+names[CurrentPage];
        }
        private string Subtitle()
        {
            return new[]{"三千大道，自在修仙","观星海 · 入仙途","一袭长衣，踏遍山河","凝神入定 · 万法归心","藏器于身，待时而动","一方行囊，收尽天地","四系灵根 · 万法同源","魂光流转 · 玉蕴天机","破云入境 · 以战问道","山河为卷，仙途为章","同道相逢，共问长生","云间盛会，与君同行","仙途有礼，不负相逢","仙路同行，羁绊相生","群英论道 · 天下争锋","一方洞天，四时安宁","随心而行 · 自在修仙"}[CurrentPage];
        }
        private Transform Card(string name,float x,float y,float w,float h)
        {
            var root=Rect(_body,name,x,y,w,h);
            string skin=CurrentPage==6||CurrentPage==7||CurrentPage==14?"plum_dark":CurrentPage==11||CurrentPage==12?"red_lacquer":"jade_dark";
            ImmortalArtKit.Art(root,"panels",skin,-28,-28,w+56,h+56,false);
            return root;
        }
        private void Note(string value){if(_feedback!=null)_feedback.text="预览 · "+value;}
        private void Action(Transform p,string label,float x,float y,float w,UnityEngine.Events.UnityAction action)
        {Button(p,label,label,x,y,w,52,Alpha(_accent*.33f,1),action);}
        private void Icon(Transform p,int index,float x,float y,float size)
        {
            string[] names={"sword","crown","robe","bracer","pendant","boots","pill","ore","spirit_stone","lotus","potion","talisman","book","crystal","gift","token"};
            ImmortalArtKit.Art(p,"items",names[Mathf.Clamp(index,0,15)],x,y,size,size);
        }
        private void Hero(Transform p,bool female,float x,float y,float w,float h)
        {
            Foreground(p,female?"hero_female":"hero_male",x,y,w,h);
        }
        private void JadeIcon(Transform p,int index,float x,float y,float size)
        {
            string[] names={"flame","arrow","tortoise","wolf","lightning","dragon"};
            ImmortalArtKit.Art(p,"souljades",names[index%6],x,y,size,size);
        }
        private void Tabs(string[] names,float width=180)
        {
            for(int i=0;i<names.Length;i++)
            {
                int n=i;var b=Button(_body,"Tab"+i,names[i],i*(width+12),0,width,48,Color.clear,()=>{_tab=n;_selection=0;Build();});
                var art=ImmortalArtKit.Art(b.transform,"controls",_tab==i?"tab_active":"tab_inactive",-5,-15,width+10,78,false);art.transform.SetAsFirstSibling();b.targetGraphic=art;if(_tab==i)b.GetComponentInChildren<TMP_Text>().color=new Color(.18f,.1f,.03f);
            }
        }
        private void Login()
        {
            Text(_body,"Slogan","三 千 大 道\n自 在 修 仙",36,150,700,260,70);
            Text(_body,"Poem","御剑乘风起，问道九重天。",42,430,650,55,28,_accent);
            var c=Card("LoginCard",884,40,446,580);
            Text(c,"Welcome","重返仙途",30,28,386,60,38,_accent);
            Input(c,"Account","账号 / 道号",30,124,386,Alpha(_ink,1));
            var password=Input(c,"Password","密码",30,206,386,Alpha(_ink,1));password.contentType=TMP_InputField.ContentType.Password;
            Action(c,"一区 · 云海仙门   ﹀",30,294,386,ServerPicker);
            Action(c,"进入仙途",30,394,386,()=>ShowPage(1));
            Action(c,"创建账号",30,476,180,Register);
            Action(c,"游客预览",236,476,180,()=>ShowPage(1));
        }
        private void ServerPicker()
        {
            var c=Modal("选择仙域","服务器列表为设计示意");
            for(int i=0;i<4;i++){int n=i;Action(c,new[]{"一区  云海仙门 · 流畅","二区  青莲剑域 · 流畅","三区  紫霄天境 · 繁忙","四区  蓬莱仙岛 · 维护"}[i],32,150+i*64,576,()=>{Note("已选择仙域 "+(n+1));Destroy(_modal);});}
        }
        private void Lobby()
        {
            Foreground(_body,"portal",590,-60,630,650);
            Hero(_body,_female,285,-70,620,730);
            var player=Card("Player",0,10,330,120);
            ImmortalArtKit.Art(player,"portraits","male",6,4,108,108);
            Text(player,"Name","清风道人",125,12,195,44,28,_accent);Text(player,"Realm","筑基 · 初期",125,64,195,34,22);
            var q=Card("Quest",0,370,310,170);Text(q,"Title","仙途指引",20,8,270,45,28,_accent);Text(q,"Goal","青云试炼 · 初窥仙途",20,68,270,42,22);Action(q,"前往",140,112,150,()=>ShowPage(9));
            int[] pages={10,11,12,14};string[] icons={"sect","activity","welfare","rank"};
            for(int i=0;i<4;i++){int n=pages[i];var hit=Button(_body,"Shortcut"+i,PageNames[n],1160,i*132,150,125,Color.clear,()=>ShowPage(n));ImmortalArtKit.Art(hit.transform,"navigation",icons[i],20,0,110,90);var label=hit.GetComponentInChildren<TMP_Text>();label.rectTransform.anchoredPosition=new Vector2(14,-86);label.rectTransform.sizeDelta=new Vector2(122,36);}
            int[] dest={2,3,4,5,7,8};string[] glyph={"character","cultivation","equipment","inventory","souljade","battle"};
            for(int i=0;i<6;i++){int n=dest[i];var hit=Button(_body,"MainNav"+i,PageNames[n],i*224,575,210,96,Color.clear,()=>ShowPage(n));ImmortalArtKit.Art(hit.transform,"navigation",glyph[i],10,0,76,76);ImmortalArtKit.Art(hit.transform,"controls","tab_inactive",65,32,145,58,false);var label=hit.GetComponentInChildren<TMP_Text>();label.transform.SetAsLastSibling();label.rectTransform.anchoredPosition=new Vector2(80,-35);label.rectTransform.sizeDelta=new Vector2(120,50);}
            Action(_body,"洞府",0,220,150,()=>ShowPage(15));Action(_body,"道侣",165,220,150,()=>ShowPage(13));
        }
        private void Character() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Character, _accent, _ink, Card);
        private void Cultivation() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Cultivation, _accent, _ink, Card);
        private void Equipment() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Equipment, _accent, _ink, Card);
        private void Inventory() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Inventory, _accent, _ink, Card);
        private void Talents() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Talents, _accent, _ink, Card);
        private void SoulJade() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.SoulJade, _accent, _ink, Card);
        private void Battle() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Battle, _accent, _ink, Card);
        private void Tasks() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Tasks, _accent, _ink, Card);
        private void Sect() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Sect, _accent, _ink, Card);
        private void Events() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Events, _accent, _ink, Card);
        private void Gifts() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Gifts, _accent, _ink, Card);
        private void Partners() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Partners, _accent, _ink, Card);
        private void Ranking() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Ranking, _accent, _ink, Card);
        private void Estate() => ImmortalPreviewCatalog.Draw(_body, ImmortalPreviewCatalog.Page.Estate, _accent, _ink, Card);
        private void Settings()
        {
            Tabs(new[]{"声音","画面","操作"},190);var c=Card("Settings",0,80,1330,590);
            Text(c,"Title",new[]{"声音设置","画面设置","操作设置"}[_tab],34,24,1240,60,34,_accent);
            if(_tab==0){Text(c,"Volume","主音量    "+Mathf.RoundToInt(_volume*100)+"%",34,150,900,60,30);Bar(c,34,252,970,_volume,_accent);Action(c,"−",1050,224,100,()=>{_volume=Mathf.Clamp01(_volume-.1f);Build();});Action(c,"+",1180,224,100,()=>{_volume=Mathf.Clamp01(_volume+.1f);Build();});Text(c,"Help","拖动条与数值状态的设计示意；不会改变设备音量。",34,376,1200,80,25);}
            else if(_tab==1){string[] modes={"流畅","均衡","精致"};for(int i=0;i<3;i++){int n=i;Action(c,modes[i],34+i*420,160,390,()=>Note("已选中画质方案："+modes[n]+"（仅预览）"));}Text(c,"Resolution","显示比例   16:9\n参考分辨率   1600 × 900\n窗口变化时等比缩放，不拉伸美术",34,310,1200,170,28);}
            else Text(c,"Controls","点击条目：查看详情\n滚轮：滚动列表\nESC：关闭弹窗 / 返回大厅\n底部界面目录：切换所有页面",34,140,1200,300,30);
        }
        private static void Bar(Transform p,float x,float y,float width,float amount,Color color)
        {
            ImmortalArtKit.Art(p,"meters","track",x,y-8,width,38,false);
            var fill=ImmortalArtKit.Art(p,"meters","fill_green",x+5,y-8,width-10,38,false);
            fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;fill.fillAmount=Mathf.Clamp01(amount);
        }
        private Transform Modal(string title,string description)
        {
            if(_modal!=null){_modal.SetActive(false);Destroy(_modal);}
            var shade=Box(_design,"Modal",0,0,1600,900,new Color(0,0,0,.72f));shade.raycastTarget=true;_modal=shade.gameObject;
            var c=Rect(shade.transform,"Dialog",480,170,640,560);
            ImmortalArtKit.Art(c,"panels","jade_dark",-35,-35,710,630,false);
            Text(c,"Title",title,44,24,552,64,36,_accent);Text(c,"Description",description,44,112,552,330,26);
            Action(c,"关闭",44,478,552,()=>{_modal.SetActive(false);Destroy(_modal);});return c;
        }

        private void OpenCatalog()
        {
            var c=Modal("仙途 · 界面目录","");
            for(int i=0;i<PageNames.Length;i++){int n=i;Button(c,"Go"+i,PageNames[i],34+i%3*194,112+i/3*57,184,47,Color.white,()=>ShowPage(n));}
        }
        private void Register()
        {
            var c=Modal("创建账号","");
            Input(c,"NewAccount","输入道号",44,124,552,Color.white);
            var pw=Input(c,"NewPassword","设置密码",44,206,552,Color.white);pw.contentType=TMP_InputField.ContentType.Password;
            var confirm=Input(c,"ConfirmPassword","再次输入密码",44,288,552,Color.white);confirm.contentType=TMP_InputField.ContentType.Password;
            Action(c,"确认创建",44,384,552,()=>{Note("注册表单展示完成，账号服务尚未接入。");_modal.SetActive(false);Destroy(_modal);});
        }
    }
}
