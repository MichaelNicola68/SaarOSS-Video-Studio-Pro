using System;
using System.Speech.Recognition;
using System.Text;
using System.Threading;
using System.Linq;
using System.Globalization;
class LocalCaptions {
    [STAThread] static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        try{
            RecognizerInfo model=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r=>r.Culture.Name=="de-DE");
            if(model==null)throw new Exception("Die deutsche Windows-Desktopspracherkennung (de-DE) ist nicht verfügbar.");
            using(var sr=new SpeechRecognitionEngine(model))
            using(var done=new ManualResetEvent(false)){
                if(args.Length==0){Console.WriteLine(model.Description);return 0;}
                sr.LoadGrammar(new DictationGrammar());
                sr.SetInputToWaveFile(args[0]);
                Exception error=null;
                sr.SpeechRecognized+=delegate(object source,SpeechRecognizedEventArgs ev){
                    var result=ev.Result;
                    if(result.Audio==null||string.IsNullOrWhiteSpace(result.Text))return;
                    Console.WriteLine("{0}|{1}|{2}",(long)result.Audio.AudioPosition.TotalMilliseconds,(long)result.Audio.Duration.TotalMilliseconds,Convert.ToBase64String(Encoding.UTF8.GetBytes(result.Text)));
                };
                sr.RecognizeCompleted+=delegate(object source,RecognizeCompletedEventArgs ev){error=ev.Error;done.Set();};
                sr.RecognizeAsync(RecognizeMode.Multiple);
                done.WaitOne();
                if(error!=null)throw error;
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 2;}
    }
}