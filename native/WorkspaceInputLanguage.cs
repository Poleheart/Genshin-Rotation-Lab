using System.Runtime.InteropServices;

namespace Rotation;

// Keep the user's keyboard layout. Shortcut targets temporarily suspend
// composition and use the alphanumeric mode of the same Chinese IME.
sealed class WorkspaceInputLanguage {
  [DllImport("user32.dll")] static extern nint GetKeyboardLayout(uint thread);

  nint savedLayout;
  ImeConversionModeValues savedMode;
  InputMethodState savedState;
  bool foreground;
  internal static bool CanType(object target)=>target is TextBoxBase {IsReadOnly:false} or
    ComboBox {IsEditable:true,IsReadOnly:false} or PasswordBox;
  internal static nint Current=>GetKeyboardLayout(0);
  internal static bool SimplifiedChinese(nint layout)=>((long)layout&0xffff)==0x0804;
  internal void Install(Application app){
    foreach(var type in new[]{typeof(UIElement),typeof(ContentElement)}){
      EventManager.RegisterClassHandler(type,Keyboard.PreviewGotKeyboardFocusEvent,
        new KeyboardFocusChangedEventHandler((sender,e)=>{
          if(sender!=e.NewFocus)return;
          // Suspend TSF on the focused control before it handles Ctrl+Space.
          // Leave the IME enabled so the Pinyin indicator remains available.
          var target=(DependencyObject)sender;
          bool suspend=!CanType(sender);
          if(InputMethod.GetIsInputMethodSuspended(target)!=suspend)
            target.SetCurrentValue(InputMethod.IsInputMethodSuspendedProperty,suspend);
        }),true);
      EventManager.RegisterClassHandler(type,Keyboard.GotKeyboardFocusEvent,
        new KeyboardFocusChangedEventHandler((sender,e)=>{if(sender==e.NewFocus&&foreground)Update(Keyboard.FocusedElement);}),true);
    }
    app.Activated+=(_,_)=>{foreground=true;Update(Keyboard.FocusedElement);};
    app.Deactivated+=(_,_)=>{foreground=false;Restore();};
    app.Exit+=(_,_)=>Restore();
  }
  void Update(IInputElement focus){
    if(focus==null)return;
    if(CanType(focus)){Restore();return;}
    var layout=Current;
    if(savedLayout!=layout)savedLayout=0;
    if(!SimplifiedChinese(layout)||savedLayout!=0)return;
    try{
      var ime=InputMethod.Current;
      var mode=ime.ImeConversionMode;
      var state=ime.ImeState;
      if(!mode.HasFlag(ImeConversionModeValues.Native)&&state!=InputMethodState.On)return;
      savedMode=mode;savedState=state;savedLayout=layout;
      // Pinyin versions expose their 中/英 switch through the open state,
      // the native conversion flag, or both. Never activate an English HKL.
      if(mode.HasFlag(ImeConversionModeValues.Native))
        ime.ImeConversionMode=ImeConversionModeValues.Alphanumeric;
      if(ime.ImeState==InputMethodState.On)ime.ImeState=InputMethodState.Off;
    }catch(COMException){ } // A TSF provider may not expose both values.
  }
  void Restore(){
    if(savedLayout==0)return;
    var layout=savedLayout;savedLayout=0;
    if(layout!=Current)return;
    try{
      var ime=InputMethod.Current;
      if(ime.ImeState!=savedState)ime.ImeState=savedState;
      if(ime.ImeConversionMode!=savedMode)ime.ImeConversionMode=savedMode;
    }catch(COMException){ } // Text services may have shut down with the window.
  }
}
partial class MainWin {
  bool WorkspaceControlSpace(KeyEventArgs e){
    if(Keyboard.Modifiers!=ModifierKeys.Control||workspace==null||areaPopup?.IsOpen==true||
       !Preferences.Matches("area.maximize",Key.Space,ModifierKeys.Control))return false;
    if(e.Key!=Key.Space&&!(e.Key==Key.ImeProcessed&&e.ImeProcessedKey==Key.Space))return false;
    // Keep Ctrl+Space available to the input method, including compositions
    // and editable ComboBox templates. Nothing else should handle this chord.
    if(WorkspaceInputLanguage.CanType(Keyboard.FocusedElement)||WorkspaceInputLanguage.CanType(e.OriginalSource)||
       Keyboard.FocusedElement is ComboBox {IsDropDownOpen:true}||composing!=null&&
       compositionOwner?.TryGetTarget(out var owner)==true&&owner==Keyboard.FocusedElement)return true;
    if(!e.IsRepeat)DispatchWorkspaceCommand("area.maximize",CommandArea());
    return e.Handled=true;
  }
}
