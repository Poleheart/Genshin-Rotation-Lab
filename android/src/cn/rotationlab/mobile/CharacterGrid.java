package cn.rotationlab.mobile;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.drawable.ColorDrawable;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.widget.BaseAdapter;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.GridView;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.text.Collator;
import java.util.ArrayList;
import java.util.List;
import java.util.LinkedHashMap;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.Collections;
import java.util.function.IntConsumer;
import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** One native picker for the roster, saved builds and scanned characters. */
final class CharacterGrid extends Panel {
    static final int TEAM_DATA=0,SAVED=1,SCAN=2,CATALOG=3,QUICK=4;
    static final String[] ORDER={"等级从高→低","等级从低→高","名称 A→Z","名称 Z→A"};
    static final String[] SOURCE={"队伍","练度库","背包","图鉴"};
    final int target,mode;
    final Inventory sourceBag;
    Set<String> preferred=Collections.emptySet();
    int preferredSource=-1;
    final IntConsumer inventoryAction;
    final boolean includeMissing;
    final List<Entry> rows=new ArrayList<>();
    final List<Entry> visible=new ArrayList<>();
    final Collator chinese=Collator.getInstance(Locale.CHINA);
    final Sheet sheet;
    final GridView grid;
    final EditText search;
    final TextView heading,order,filter,hint;
    final LinearLayout tools,empty;
    final Glyph find;
    final BaseAdapter adapter;
    int sort;
    String[] selected={"","","",""};

    static final class Entry {
        final int source,index,level,cons,star;
        final String id,name,element,elementName,weaponType,details,kind,label,search;
        final JSONObject member;
        final boolean sample,missing,custom;
        final List<Entry> alternatives=new ArrayList<>();
        Entry(Lab lab,int source,int index,JSONObject data){
            this(lab,source,index,data,lab.tools.inventory.sample);
        }
        Entry(Lab lab,int source,int index,JSONObject data,boolean practice){
            this.source=source;
            this.index=index;
            sample=source==SCAN && practice;
            missing=source==SCAN && data.optBoolean("missing");
            member=source==SAVED?o(data,"member"):source==CATALOG?o(data,"default"):data;
            id=str(source==CATALOG?data:member,source==SCAN?"key":"id","");
            JSONObject p=lab.people.get(id);
            custom=p==null && member.has("avatar");
            if(p==null)p=source==CATALOG?data:o(member,"avatar");
            name=str(p,"name",str(member,"name",id.isEmpty()?"未知角色":id));
            element=str(p,"el",str(p,"element",str(member,"element","")));
            elementName=lab.element(element);
            weaponType=o(lab.catalog,"types").optString(str(p,"type",str(p,"weaponType","")),"");
            star=a(p,"info").optInt(0,member.optInt("star",-1));
            level=source==CATALOG?-1:integer(member,"level",1,100);
            cons=source==CATALOG?-1:integer(member,"cons",0,6);
            kind=custom?"自制蓝图":str(p,"kind","");
            label=source==SAVED?lab.team.profileCopies.title(data):"";
            String weapon=source==SCAN?"":lab.weapon(member);
            List<String> facts=new ArrayList<>();
            if(!elementName.isEmpty())facts.add(elementName+"元素");
            if(!weaponType.isEmpty())facts.add(weaponType);
            if(star>0)facts.add(star+" 星");
            if(!kind.isEmpty()&&!"正式版".equals(kind))facts.add(kind);
            if(level>0)facts.add("等级 "+level);
            if(cons>=0)facts.add(cons+" 命");
            if(!weapon.isEmpty())facts.add(weapon);
            details=String.join(" · ",facts);
            StringBuilder tokens=new StringBuilder(id).append(' ').append(name).append(' ').append(str(p,"alias",""))
                    .append(' ').append(label).append(' ').append(element).append(' ').append(details)
                    .append(' ').append(str(a(p,"info"),1)).append(' ').append(sourceName());
            if(source==SAVED||source==TEAM_DATA)lab.team.profileCopies.indexMember(tokens,member);
            search=tokens.toString().toLowerCase(Locale.ROOT);
        }
        static int integer(JSONObject data,String key,int low,int high){
            double n=data.optDouble(key,Double.NaN);
            return n>=low&&n<=high&&n==Math.rint(n)?(int)n:-1;
        }
        boolean current(){return source==TEAM_DATA;}
        String sourceName(){return source==SCAN&&sample?"练习背包":SOURCE[source];}
        String grade(){return source==CATALOG?"图鉴":level<0?"Lv.—":"Lv."+level;}
        String tag(){
            if(missing)return "未扫到";
            if(source==CATALOG)return "正式版".equals(kind)?"":kind;
            if(current())return "队伍";
            if(source==SAVED)return "已存";
            return sample?"练习":"背包";
        }
        boolean matches(String[] filters,String[] tokens){
            if(!filters[0].isEmpty()&&!filters[0].equals(sourceName()))return false;
            if(!filters[1].isEmpty()&&!filters[1].equals(elementName))return false;
            if(!filters[2].isEmpty()&&!filters[2].equals(weaponType))return false;
            if(!filters[3].isEmpty()&&!filters[3].equals(star+" 星"))return false;
            for(String word:tokens)if(!search.contains(word))return false;
            return true;
        }
    }

    CharacterGrid(Lab lab,int target,int mode,boolean includeMissing,IntConsumer inventoryAction){
        super(lab);
        this.target=target;this.mode=mode;this.includeMissing=includeMissing;this.inventoryAction=inventoryAction;
        Inventory bag=lab.tools.inventory;
        if(mode==QUICK&&bag.sample){
            sourceBag=new Inventory(lab);
            sourceBag.personal=bag.personal;
        }else sourceBag=bag;
        String title=mode==QUICK?"我的角色":mode==SAVED?"本机练度库":mode==SCAN?(lab.tools.inventory.sample?"练习背包角色":"已扫描角色"):"全部角色";
        sheet=new Sheet(title);
        sheet.outer.removeAllViews();
        sheet.outer.setPadding(0,0,0,0);
        LinearLayout header=line();
        pad(header,5,1);
        Glyph back=new Glyph(0);
        back.setContentDescription("关闭");
        clickable(back,sheet::close);
        header.addView(back,size(dp(48),dp(48)));
        heading=label(title,18,0xff252731,true);
        sheet.dragTitle(heading);
        heading.setGravity(Gravity.CENTER);
        heading.setSingleLine();
        heading.setEllipsize(TextUtils.TruncateAt.END);
        flex(header,heading);
        search=input("",false);
        search.setHint("名称、别名或关键词");
        search.setContentDescription("搜索角色");
        search.setImeOptions(EditorInfo.IME_ACTION_SEARCH);
        search.setVisibility(View.GONE);
        search.setOnEditorActionListener((v,action,event)->{
            if(action!=EditorInfo.IME_ACTION_SEARCH)return false;
            keyboard(false);
            return true;
        });
        onText(search,v->refresh());
        flex(header,search);
        find=new Glyph(1);
        find.setContentDescription("搜索角色");
        clickable(find,this::toggleSearch);
        header.addView(find,size(dp(48),dp(48)));
        sheet.mountFull(header);
        tools=line();
        pad(tools,6,0);
        order=action(ORDER[0]+"  ▾",0xff3f485a,0,this::sortMenu);
        order.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        order.setSingleLine();
        order.setEllipsize(TextUtils.TruncateAt.END);
        flex(tools,order);
        LinearLayout filters=line();
        filters.addView(new Glyph(2),size(dp(18),dp(24)));
        filter=label("筛选",14,0xff3f485a,true);
        pad(filter,6,0);
        filters.addView(filter);
        filters.setMinimumHeight(dp(48));
        filters.setMinimumWidth(dp(68));
        filters.setGravity(Gravity.CENTER);
        filters.setContentDescription("筛选");
        clickable(filters,this::filterMenu);
        tools.addView(filters);
        hint=label("",12,HINT,false);
        pad(hint,14,4);
        hint.setMaxLines(2);
        hint.setEllipsize(TextUtils.TruncateAt.END);
        FrameLayout body=new FrameLayout(host);
        grid=new GridView(host){
            @Override protected void onMeasure(int widthSpec,int heightSpec){
                int px=MeasureSpec.getSize(widthSpec)-getPaddingLeft()-getPaddingRight();
                int n=columns(px,host.getResources().getDisplayMetrics().density);
                if(getNumColumns()!=n)setNumColumns(n);
                super.onMeasure(widthSpec,heightSpec);
            }
        };
        grid.setPadding(dp(14),dp(7),dp(14),dp(12));
        grid.setHorizontalSpacing(dp(6));grid.setVerticalSpacing(dp(5));
        grid.setStretchMode(GridView.STRETCH_COLUMN_WIDTH);
        grid.setVerticalScrollBarEnabled(false);
        grid.setSelector(new ColorDrawable(0x1800685d));
        grid.setDrawSelectorOnTop(true);
        grid.setContentDescription("角色卡片");
        body.addView(grid,new FrameLayout.LayoutParams(MATCH_PARENT,MATCH_PARENT));
        empty=col();
        empty.setGravity(Gravity.CENTER);
        empty.addView(note("没有找到匹配的角色"));
        empty.addView(button("清空搜索和筛选",()->{
            selected=new String[]{"","","",""};
            search.setText("");
            keyboard(false);
            refresh();
        }));
        body.addView(empty,new FrameLayout.LayoutParams(MATCH_PARENT,MATCH_PARENT));
        grid.setEmptyView(empty);
        adapter=new BaseAdapter(){
            @Override public int getCount(){return visible.size();}
            @Override public Entry getItem(int i){return visible.get(i);}
            @Override public long getItemId(int i){return i;}
            @Override public View getView(int i,View old,ViewGroup parent){
                Tile tile=old instanceof Tile?(Tile)old:new Tile();
                tile.bind(getItem(i));
                return tile;
            }
        };
        grid.setAdapter(adapter);
        grid.setOnItemClickListener((parent,v,pos,id)->{
            if(pos>=visible.size())return;
            Entry entry=visible.get(pos);
            run(()->select(entry));
        });
        LinearLayout panel=new LinearLayout(host){
            @Override protected void onMeasure(int ws,int hs){
                int available=MeasureSpec.getSize(hs);
                if(MeasureSpec.getMode(hs)==MeasureSpec.UNSPECIFIED)
                    available=(int)(host.getResources().getDisplayMetrics().heightPixels*.9f);
                tools.setVisibility(available<dp(185)?GONE:VISIBLE);
                hint.setVisibility(available<dp(310)?GONE:VISIBLE);
                super.onMeasure(ws,MeasureSpec.makeMeasureSpec(available,MeasureSpec.EXACTLY));
            }
        };
        panel.setOrientation(LinearLayout.VERTICAL);
        add(panel,header,tools);
        divider(panel);
        panel.addView(hint);
        panel.addView(body,expand());
        sheet.outer.addView(panel,size(MATCH_PARENT,MATCH_PARENT));
        readRows();
    }

    static int columns(int usableWidth,float density){
        int width=Math.round(usableWidth/Math.max(.1f,density));
        return width<205?2:width<316?3:Math.min(9,Math.max(4,(width+6)/84));
    }

    void prefer(Set<String> ids,int source){
        preferred=ids;preferredSource=source;
        rows.sort((a,b)->Boolean.compare(prioritized(b),prioritized(a)));
        refresh();
    }
    boolean prioritized(Entry row){return row.source==preferredSource&&preferred.contains(row.id);}

    void readRows(){
        rows.clear();
        if(mode==CATALOG)for(int i=0;i<members().length();i++)
            rows.add(new Entry(lab,TEAM_DATA,i,actor(i)));
        if(mode!=SCAN){
            JSONArray profiles=lab.team.profileCopies.list();
            for(int i=profiles.length()-1;i>=0;i--)
                rows.add(new Entry(lab,SAVED,i,at(profiles,i)));
        }
        Inventory bag=sourceBag;
        if(mode!=SAVED && bag.state()!=null){
            JSONArray entries=bag.items();
            for(int i=0;i<entries.length();i++){
                JSONObject item=at(entries,i);
                if("characters".equals(item.optString("kind")) && (includeMissing||!item.optBoolean("missing")))
                    rows.add(new Entry(lab,SCAN,i,item,bag.sample));
            }
        }
        if(mode==CATALOG){
            JSONArray people=a(catalog(),"people");
            for(int i=0;i<people.length();i++)rows.add(new Entry(lab,CATALOG,i,at(people,i)));
        }
        refresh();
    }

    void show(){
        sheet.show();
        Inventory bag=lab.tools.inventory;
        if(mode==CATALOG && bag.state()==null)bag.ready(()->{
            if(sheet.dialog.isShowing()&&bag.items().length()>0)readRows();
        });
    }

    void refresh(){
        String[] tokens=search.getText().toString().trim().toLowerCase(Locale.ROOT).split("\\s+");
        visible.clear();
        Map<String,Entry> first=new LinkedHashMap<>();
        for(Entry row:rows){
            row.alternatives.clear();
            if(!row.matches(selected,tokens))continue;
            if(mode==CATALOG||mode==QUICK){
                Entry previous=first.get(row.id);
                if(previous!=null){previous.alternatives.add(row);continue;}
                first.put(row.id,row);
            }
            visible.add(row);
        }
        visible.sort((a,b)->{
            if(sort==0&&prioritized(a)!=prioritized(b))return prioritized(a)?-1:1;
            if(sort<2){
                if((a.level<0)!=(b.level<0))return a.level<0?1:-1;
                if(a.level!=b.level)return sort==0?b.level-a.level:a.level-b.level;
                if(a.source!=b.source)return a.source-b.source;
                if(a.current())return a.index-b.index;
            }
            int name=chinese.compare(a.name,b.name);
            return sort==3?-name:name;
        });
        String context=mode==QUICK?"点卡片入队":mode==CATALOG?(target<0?"添加队员":"替换"+name(target)):
                mode==SAVED?"点角色查看配装":lab.tools.inventory.sample?"练习背包":"本机背包";
        List<String> active=new ArrayList<>();
        for(String f:selected)if(!f.isEmpty())active.add(f);
        String guide=mode==CATALOG?"右上角为命座，图鉴使用默认配装":"右上角为命座";
        if(mode==QUICK)guide=preferred.isEmpty()?"多份配装可选":"刚导入的角色在前";
        if(mode==QUICK || (!host.files.uid.isEmpty()&&(mode!=SCAN||!sourceBag.sample)))
            context=host.files.account()+" · "+context;
        String count=visible.size()+(mode==SAVED?" 份":" 位");
        hint.setText(context+"  ·  "+count+"  ·  "+(active.isEmpty()?guide:String.join(" / ",active)));
        filter.setText(active.isEmpty()?"筛选":"筛选 "+active.size());
        filter.setTextColor(active.isEmpty()?0xff3f485a:PRIMARY);
        order.setText(ORDER[sort]+"  ▾");
        adapter.notifyDataSetChanged();
        grid.setSelection(0);
    }

    void keyboard(boolean show){
        InputMethodManager ime=(InputMethodManager)host.getSystemService(Context.INPUT_METHOD_SERVICE);
        if(ime==null)return;
        if(show){
            search.requestFocus();
            search.post(()->{if(search.hasFocus()&&sheet.dialog.isShowing())ime.showSoftInput(search,InputMethodManager.SHOW_IMPLICIT);});
        }else ime.hideSoftInputFromWindow(search.getWindowToken(),0);
    }

    void toggleSearch(){
        boolean open=search.getVisibility()!=View.VISIBLE;
        if(!open){keyboard(false);search.setText("");search.clearFocus();}
        search.setVisibility(open?View.VISIBLE:View.GONE);
        heading.setVisibility(open?View.GONE:View.VISIBLE);
        find.shape=open?3:1;
        find.setContentDescription(open?"收起并清空搜索":"搜索角色");
        find.invalidate();
        if(open)keyboard(true);
    }

    void sortMenu(){
        keyboard(false);
        Sheet menu=new Sheet("角色排序");
        for(int i=0;i<ORDER.length;i++){
            int index=i;
            menu.option(ORDER[i],index==sort?"当前排序":"",()->{sort=index;refresh();});
        }
        menu.show();
    }

    void filterMenu(){
        keyboard(false);
        Sheet menu=new Sheet("筛选角色");
        String[] draft=selected.clone();
        Runnable apply=()->{selected=draft;refresh();};
        if(mode==CATALOG)group(menu,draft,0,"来源",new String[]{"队伍","练度库",lab.tools.inventory.sample?"练习背包":"背包","图鉴"},3);
        if(mode==QUICK)group(menu,draft,0,"来源",new String[]{"练度库","背包"},3);
        group(menu,draft,1,"元素",new String[]{"火","水","风","雷","草","冰","岩"},4);
        group(menu,draft,2,"武器类型",new String[]{"单手剑","双手剑","长柄武器","弓","法器"},3);
        group(menu,draft,3,"星级",new String[]{"5 星","4 星"},3);
        flex(menu.footer,button("重置",()->{
            selected=new String[]{"","","",""};
            refresh();
            menu.close();
        }));
        menu.submit("应用筛选",apply);
        menu.show();
    }

    void group(Sheet menu,String[] draft,int slot,String title,String[] options,int columns){
        menu.body.addView(label(title,14,HINT,true));
        List<TextView> buttons=new ArrayList<>();
        Runnable repaint=()->{
            for(int i=0;i<buttons.size();i++){
                TextView button=buttons.get(i);
                boolean on=draft[slot].equals(i==0?"":options[i-1]);
                button.setSelected(on);
                button.setTextColor(on?PAPER:INK);
                button.setBackground(bg(on?PRIMARY:BG,10,0));
            }
        };
        for(int i=0;i<=options.length;){
            LinearLayout line=line();
            for(int j=0;j<columns;j++,i++){
                if(j>0)gap(line,6);
                if(i>options.length){flex(line,new View(host));continue;}
                String key=i==0?"":options[i-1];
                TextView item=button(key.isEmpty()?"全部":key,()->{draft[slot]=key;repaint.run();});
                item.setContentDescription(title+" · "+item.getText());
                pad(item,2,3);
                buttons.add(item);
                flex(line,item);
            }
            menu.body.addView(line);
            gap(menu.body,6);
        }
        repaint.run();
    }

    void select(Entry entry){
        keyboard(false);
        if((mode==CATALOG||mode==QUICK) && !entry.alternatives.isEmpty()){
            List<Entry> items=new ArrayList<>();
            items.add(entry);
            items.addAll(entry.alternatives);
            String title=entry.name+" · 选择配装";
            if(items.size()>LocalCopies.RECENT){
                List<Choice> choices=new ArrayList<>();
                for(int i=0;i<items.size();i++){
                    Entry e=items.get(i);
                    choices.add(new Choice(""+i,actionName(e),e.details,e.search).colored(e.name,e.element));
                }
                pick(title,choices,"",key->bring(items.get(Integer.parseInt(key))),true);
            }else{
                Sheet menu=new Sheet(title);
                QuickRoster.tint(menu.heading,entry.name,entry.element);
                for(Entry e:items){
                    menu.option(actionName(e),e.details,()->bring(e));
                    QuickRoster.tintLast(menu,e.name,e.element);
                }
                menu.show();
            }
        }else bring(entry);
    }

    String actionName(Entry entry){
        return entry.current()?(entry.index==target?"调整角色设置":"队内第 "+(entry.index+1)+" 位"):
                entry.source==SAVED?"已存 · "+entry.label:entry.source==SCAN?entry.sourceName()+" · 扫描配装":"图鉴默认配装";
    }

    void bring(Entry entry){
        sheet.close();
        if(mode==SCAN){inventoryAction.accept(entry.index);return;}
        if(mode==QUICK){
            if(entry.source==SCAN)sourceBag.wear(entry.member,target,true);
            else new QuickRoster(lab).saved(entry.index,target);
            return;
        }
        if(entry.source==SCAN){
            lab.tools.inventory.wear(entry.member,target);
        }else if(entry.source==SAVED){
            lab.team.openProfile(entry.index,target);
        }else if(entry.current()&&(entry.index==target || target<0)){
            lab.team.attributes(entry.index);
        }else if(entry.source==CATALOG && target>=0 && entry.id.equals(actor(target).optString("id"))){
            confirm("使用图鉴默认配装？","将替换当前草稿中"+entry.name+"的练度与装备。","使用默认配装",
                    ()->lab.team.install(target,entry.member));
        }else lab.team.install(target,entry.member);
    }

    final class Tile extends LinearLayout {
        final CharacterCard card;
        final TextView name,caption;
        Tile(){
            super(host);
            setOrientation(VERTICAL);
            setPadding(0,dp(2),0,0);
            card=new CharacterCard(CharacterGrid.this);
            addView(card,size(MATCH_PARENT,WRAP_CONTENT));
            name=label("",14,0xff67553f,false);
            name.setGravity(Gravity.CENTER_HORIZONTAL|Gravity.TOP);
            name.setLines(2);
            name.setEllipsize(TextUtils.TruncateAt.END);
            name.setIncludeFontPadding(false);
            name.setPadding(0,dp(7),0,0);
            name.setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
            addView(name,size(MATCH_PARENT,WRAP_CONTENT));
            caption=label("",11,HINT,false);
            if(mode==SAVED||mode==QUICK){
                caption.setGravity(Gravity.CENTER_HORIZONTAL);
                caption.setSingleLine();
                caption.setEllipsize(TextUtils.TruncateAt.END);
                caption.setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
                addView(caption,size(MATCH_PARENT,WRAP_CONTENT));
            }
        }
        void bind(Entry entry){
            card.bind(CharacterGrid.this,entry,mode==CATALOG||mode==QUICK||entry.missing);
            name.setText(entry.name);
            name.setTextColor(Elements.ink(entry.element));
            caption.setText(mode!=QUICK?entry.label:entry.alternatives.isEmpty()?
                    (prioritized(entry)?"刚导入":entry.sourceName()):(entry.alternatives.size()+1)+" 份配装");
            String info=entry.name+"，"+entry.sourceName()+(entry.label.isEmpty()?"":"，"+entry.label)+"，"+entry.details;
            if(entry.missing)info+="，本次未扫描到";
            if(!entry.alternatives.isEmpty())info+="，可选择 "+(entry.alternatives.size()+1)+" 份配装";
            setContentDescription(info);
        }
    }

    /** Line icons double as generous touch targets without relying on system icon fonts. */
    final class Glyph extends View {
        int shape;
        final Paint ink=new Paint(Paint.ANTI_ALIAS_FLAG);
        final Path path=new Path();
        Glyph(int shape){super(host);this.shape=shape;ink.setStrokeCap(Paint.Cap.ROUND);ink.setStrokeJoin(Paint.Join.ROUND);}
        @Override protected void onDraw(Canvas c){
            int save=c.save();
            c.translate(getWidth()*.5f,getHeight()*.5f);
            float scale=Math.min(getHeight(),getWidth())/(shape==2?19f:46f);
            c.scale(scale,scale);
            ink.setStyle(Paint.Style.STROKE);ink.setColor(0xff454d61);ink.setStrokeWidth(2);
            if(shape==0){
                ink.setColor(0xffdfe1e6);ink.setStrokeWidth(1);
                c.drawCircle(0,0,13,ink);
                ink.setColor(0xff454d61);ink.setStrokeWidth(2);
                c.drawLine(-7,0,7,0,ink);c.drawLine(-7,0,-1,-6,ink);c.drawLine(-7,0,-1,6,ink);
            }else if(shape==1){
                c.drawCircle(-2,-2,7,ink);
                c.drawLine(3,3,9,9,ink);
            }else if(shape==2){
                ink.setStyle(Paint.Style.FILL);
                path.rewind();path.moveTo(-8,-7);path.lineTo(7,-7);path.lineTo(1,0);
                path.lineTo(1,7);path.lineTo(-2,5);path.lineTo(-2,0);path.close();
                c.drawPath(path,ink);
                ink.setStrokeWidth(1.4f);
                for(int y=1;y<=7;y+=3)c.drawLine(4,y,8,y,ink);
            }else{
                c.drawLine(-6,-6,6,6,ink);c.drawLine(6,-6,-6,6,ink);
            }
            c.restoreToCount(save);
        }
    }
}
