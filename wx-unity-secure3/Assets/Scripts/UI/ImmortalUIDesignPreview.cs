using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static XiuXian.Core.FeaturePageKit;

namespace XiuXian.Core
{
    /// <summary>Isolated, non-persistent art review. Never sends requests or changes player saves.</summary>
    public sealed class ImmortalUIDesignPreview : MonoBehaviour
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
        public static ImmortalUIDesignPreview Open()
        {
            var existing = FindObjectOfType<ImmortalUIDesignPreview>();
            if (existing != null) return existing;
            var go = new GameObject("UI Design Preview - no game data", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600,900); scaler.matchWidthOrHeight = .5f;
            var preview = go.AddComponent<ImmortalUIDesignPreview>(); preview.ShowPage(1); return preview;
        }
        private void Update() { if (UnityEngine.Input.GetKeyDown(KeyCode.Escape)) { if (_modal != null) Destroy(_modal); else ShowPage(1); } }
        public void ShowPage(int index)
        {
            CurrentPage = Mathf.Clamp(index,0,PageNames.Length-1); _selection=0; _tab=0; Build();
        }
        private void Build()
        {
            if (_design != null) { _design.gameObject.SetActive(false); Destroy(_design.gameObject); }
            _modal=null; Palette();
            _design=Rect(transform,"Page_"+CurrentPage,0,0,1600,900); _design.gameObject.AddComponent<FeaturePageFit>();
            Background(_design,Art(),_ink);
            Box(_design,"Atmosphere",0,0,1600,900,new Color(.01f,.02f,.03f,.18f));
            Box(_design,"HeaderShade",186,0,1414,140,Alpha(_ink,.65f));
            Box(_design,"FooterShade",186,838,1414,62,Alpha(_ink,.85f));
            Box(_design,"Navigation",0,0,186,900,Alpha(_ink,.97f));
            Text(_design,"Brand","仙 途 · 设计册",20,20,166,50,24,_accent);
            for(int i=0;i<PageNames.Length;i++)
            {
                int n=i; var active=i==CurrentPage;
                Button(_design,"PageButton"+i,(i+1).ToString("00")+"   "+PageNames[i],12,88+i*42,162,37,active?Alpha(_accent*.35f,1):_ink,()=>ShowPage(n));
                if(active)Box(_design,"Active",12,94+i*42,3,25,_accent);
            }
            Text(_design,"Mode","UI 设计预览\n所有数值均为示意",20,815,160,58,17,Paper);
            Text(_design,"Title",PageNames[CurrentPage],224,22,600,64,42);
            Text(_design,"Subtitle",Subtitle(),226,86,1060,38,20,_accent);
            Button(_design,"ClosePreview","退出预览",1390,34,168,48,Alpha(_ink,.95f),()=>Destroy(gameObject));
            Box(_design,"HeaderRule",226,137,1330,2,Alpha(_accent,.65f));
            _body=Rect(_design,"Content",226,158,1330,670);
            _feedback=Text(_design,"Feedback","设计交互预览 · 不连接服务器、不修改存档",226,850,1328,32,19);
            switch(CurrentPage)
            {
                case 0: Login();break; case 1: Lobby();break; case 2: Character();break;
                case 3: Cultivation();break;case 4: Equipment();break;case 5: Inventory();break;
                case 6: Talents();break;case 7: SoulJade();break;case 8: Battle();break;
                case 9: Tasks();break;case 10: Sect();break;case 11: Events();break;
                case 12: Gifts();break;case 13: Partners();break;case 14: Ranking();break;
                case 15: Estate();break;case 16: Settings();break;
            }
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
            if(CurrentPage==0)return "UI/Login/Login_Background";
            if(CurrentPage==8)return "UI/Battle/block";
            if(CurrentPage==3||CurrentPage==4||CurrentPage==5)return "UI/Destinations/AmberSanctuary";
            if(CurrentPage==9||CurrentPage==10||CurrentPage==15)return "UI/Destinations/JadeMonastery";
            if(CurrentPage==11||CurrentPage==12)return "UI/Destinations/VermilionFestival";
            return "UI/Lobby/Lobby_Background";
        }
        private string Subtitle()
        {
            return new[]{"三千大道，自在修仙","观星海 · 入仙途","一袭长衣，踏遍山河","凝神入定 · 万法归心","藏器于身，待时而动","一方行囊，收尽天地","四系灵根 · 万法同源","魂光流转 · 玉蕴天机","破云入境 · 以战问道","山河为卷，仙途为章","同道相逢，共问长生","云间盛会，与君同行","仙途有礼，不负相逢","仙路同行，羁绊相生","群英论道 · 天下争锋","一方洞天，四时安宁","随心而行 · 自在修仙"}[CurrentPage];
        }
        private Transform Card(string name,float x,float y,float w,float h)
        {var c=Box(_body,name,x,y,w,h,Alpha(_ink,.92f));Box(c.transform,"Trim",0,0,w,2,Alpha(_accent,.7f));return c.transform;}
        private void Note(string value){if(_feedback!=null)_feedback.text="预览 · "+value;}
        private void Action(Transform p,string label,float x,float y,float w,UnityEngine.Events.UnityAction action)
        {Button(p,label,label,x,y,w,52,Alpha(_accent*.33f,1),action);}
        private void Icon(Transform p,int index,float x,float y,float size)
        {
            index=Mathf.Clamp(index,0,15);
            var r=Rect(p,"Icon"+index,x,y,size,size).gameObject.AddComponent<RawImage>();
            r.texture=Resources.Load<Texture2D>("UI/Destinations/ItemAtlas");
            float[] left={0,320,640,960}, right={320,640,960,1254};
            float[] top={0,344,636,930}, bottom={344,636,930,1254};
            int col=index%4,row=index/4;
            r.uvRect=new Rect(left[col]/1254f,1-bottom[row]/1254f,(right[col]-left[col])/1254f,(bottom[row]-top[row])/1254f);
            r.raycastTarget=false;
        }
        private void Hero(Transform p,bool female,float x,float y,float w,float h)
        {
            var r=Rect(p,"HeroArt",x,y,w,h).gameObject.AddComponent<RawImage>();
            r.texture=Resources.Load<Texture2D>(female?"UI/Lobby/Lobby_Female_Character_Cutout":"UI/Lobby/Lobby_Character_Cutout");r.raycastTarget=false;
            // Match the 2:3 source aspect without stretching the figure.
            r.rectTransform.sizeDelta=new Vector2(h*2/3,h);
        }
        private void JadeIcon(Transform p,int index,float x,float y,float size)
        {
            string[] names={"21_Lieyang","22_Guanri","23_Xuanwu","24_Canglang","25_Chixiao","26_Fulong"};
            var sprite=Resources.Load<Sprite>("UI/SoulJade/DesignElements/"+names[index%6]);
            if(sprite==null){Icon(p,new[]{4,8,13,9,11,15}[index%6],x,y,size);return;}
            var im=Rect(p,"JadeIcon"+index,x,y,size,size).gameObject.AddComponent<Image>();
            im.sprite=sprite;im.preserveAspect=true;im.raycastTarget=false;
        }
        private void Tabs(string[] names,float width=180)
        {for(int i=0;i<names.Length;i++){int n=i;Button(_body,"Tab"+i,names[i],i*(width+12),0,width,48,_tab==i?Alpha(_accent*.4f,1):Alpha(_ink,.94f),()=>{_tab=n;_selection=0;Build();});}}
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
            Action(c,"创建账号",30,476,180,()=>Modal("创建账号","账号注册表单将在功能开发阶段接入。"));
            Action(c,"游客预览",236,476,180,()=>ShowPage(1));
        }
        private void ServerPicker()
        {
            var c=Modal("选择仙域","服务器列表为设计示意");
            for(int i=0;i<4;i++){int n=i;Action(c,new[]{"一区  云海仙门 · 流畅","二区  青莲剑域 · 流畅","三区  紫霄天境 · 繁忙","四区  蓬莱仙岛 · 维护"}[i],32,150+i*64,576,()=>{Note("已选择仙域 "+(n+1));Destroy(_modal);});}
        }
        private void Lobby()
        {
            var player=Card("Player",0,0,340,132);Icon(player,0,12,16,100);
            Text(player,"Name","清风道人",125,20,200,45,28,_accent);Text(player,"Realm","筑基 · 初期",125,75,200,34,22);
            Text(_body,"Currency","灵石  12,800     仙玉  680",890,0,440,50,25);
            Hero(_body,_female,470,-18,450,675);
            var quest=Card("Quest",0,390,345,190);Text(quest,"Heading","仙途指引",24,18,296,44,27,_accent);Text(quest,"Goal","前往青云秘境\n完成第一次试炼",24,70,296,80,23);
            Action(quest,"前往  →",174,132,146,()=>ShowPage(9));
            int[] pages={10,11,12,14};string[] labels={"宗门","活动","福利","排行"};
            for(int i=0;i<4;i++){int p=pages[i];var c=Card("Shortcut"+p,1110,80+i*112,220,96);Icon(c,i+8,8,8,76);Action(c,labels[i],88,22,120,()=>ShowPage(p));}
            int[] bottom={2,3,4,5,7,8};string[] bnames={"角色","修炼","装备","背包","魂玉","秘境"};
            for(int i=0;i<6;i++){int p=bottom[i];Action(_body,bnames[i],i*224,608,210,()=>ShowPage(p));}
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
            else Text(c,"Controls","点击条目：查看详情\n滚轮：滚动列表\nESC：关闭弹窗 / 返回大厅\n左侧设计目录：切换所有页面",34,140,1200,300,30);
        }
        private static void Bar(Transform p,float x,float y,float width,float amount,Color color)
        {Box(p,"Track",x,y,width,12,new Color(.04f,.04f,.05f,.8f));Box(p,"Fill",x,y,width*Mathf.Clamp01(amount),12,color);}
        private Transform Modal(string title,string description)
        {
            if(_modal!=null)Destroy(_modal);
            var shade=Box(_design,"Modal",0,0,1600,900,new Color(0,0,0,.72f));shade.raycastTarget=true;_modal=shade.gameObject;
            var c=Box(shade.transform,"Dialog",480,170,640,560,Alpha(_ink,1));c.raycastTarget=true;
            Box(c.transform,"Trim",0,0,640,3,_accent);Text(c.transform,"Title",title,32,24,576,64,36,_accent);Text(c.transform,"Description",description,32,112,576,330,26);
            Action(c.transform,"关闭",32,478,576,()=>Destroy(_modal));return c.transform;
        }
    }
}
