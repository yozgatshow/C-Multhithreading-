using System.Collections.Generic;

namespace Titan.Presentation
{
    public static class Translations
    {
        private static readonly Dictionary<UiText, (string Turkish, string English)> Texts =
            new Dictionary<UiText, (string, string)>
            {
                [UiText.ExperimentTitle] = ("Tek eksenli eklem deneyi", "Single-axis joint experiment"),
                [UiText.Experiments] = ("Hazır deneyler", "Experiments"),
                [UiText.PresetStrongMotor] = ("20 N·m motor", "20 N·m motor"),
                [UiText.PresetWeakMotor] = ("10 N·m motor", "10 N·m motor"),
                [UiText.PresetGearedMotor] = ("0.5 N·m motor + 40:1 dişli", "0.5 N·m motor + 40:1 gearbox"),
                [UiText.PresetLift] = ("Yükü kaldır", "Lift the load"),
                [UiText.Controller] = ("Denetleyici", "Controller"),

                [UiText.Parameters] = ("Parametreler", "Parameters"),
                [UiText.Mechanics] = ("Mekanik", "Mechanics"),
                [UiText.Drive] = ("Tahrik", "Drive"),
                [UiText.Motion] = ("Hareket", "Motion"),
                [UiText.RestartNote] = (
                    "Mekanik veya tahrik değişince deney baştan başlar",
                    "Changing mechanics or drive restarts the experiment"),
                [UiText.LiveNote] = ("Hedefler çalışırken de değişebilir", "Targets can change while it runs"),
                [UiText.ArmLength] = ("Kol uzunluğu", "Arm length"),
                [UiText.ArmMass] = ("Kol kütlesi", "Arm mass"),
                [UiText.PayloadMass] = ("Yük kütlesi", "Payload mass"),
                [UiText.MotorTorque] = ("Motorun en büyük torku", "Motor peak torque"),
                [UiText.GearRatio] = ("Dişli oranı", "Gear ratio"),
                [UiText.JointDamping] = ("Eklem sönümü", "Joint damping"),
                [UiText.StartAngle] = ("Başlangıç açısı", "Start angle"),
                [UiText.TargetAngle] = ("Hedef açı", "Target angle"),
                [UiText.TargetSpeed] = ("Hedef hız", "Target speed"),

                [UiText.Simulated] = ("Simülasyon", "Simulation"),
                [UiText.SimulatedNote] = ("Fizik motorunun ve motor modelinin sonucu", "Result of the physics engine and motor model"),
                [UiText.Angle] = ("Açı", "Angle"),
                [UiText.Velocity] = ("Açısal hız", "Angular velocity"),
                [UiText.JointTorque] = ("Eklem torku", "Joint torque"),
                [UiText.Current] = ("Motor akımı", "Motor current"),
                [UiText.Voltage] = ("Motor gerilimi", "Motor voltage"),
                [UiText.ElectricalPower] = ("Elektrik gücü", "Electrical power"),
                [UiText.WindingTemperature] = ("Sargı sıcaklığı", "Winding temperature"),
                [UiText.Calculated] = ("Hesaplanan", "Calculated"),
                [UiText.CalculatedNote] = ("Fizik motorundan bağımsız formül", "Formula, independent of the physics engine"),
                [UiText.TorqueNeeded] = ("Bu açıda gereken tork", "Torque needed at this angle"),
                [UiText.TorqueNeededLevel] = ("Yatayda gereken tork", "Torque needed when level"),
                [UiText.TorqueAvailable] = ("Eklemde en büyük tork", "Largest torque at the joint"),
                [UiText.NoLoadSpeed] = ("Eklemin boştaki hızı", "No-load speed of the joint"),
                [UiText.CentreOfMassDistance] = ("Ağırlık merkezi uzaklığı", "Distance of centre of mass"),
                [UiText.Inertia] = ("Eylemsizlik momenti", "Moment of inertia"),
                [UiText.Estimated] = ("Denetleyici tahmini", "Controller estimate"),
                [UiText.EstimatedNote] = ("Sensörlerden, mikrodenetleyicinin gördüğü", "From the sensors, as the controller sees it"),
                [UiText.EstimatedAngle] = ("Tahmini açı", "Estimated angle"),
                [UiText.EstimatedVelocity] = ("Tahmini açısal hız", "Estimated velocity"),
                [UiText.MeasuredCurrent] = ("Ölçülen akım", "Measured current"),

                [UiText.ConditionReady] = ("Hazır", "Ready"),
                [UiText.ConditionMoving] = ("Hedefe gidiyor", "Moving to the target"),
                [UiText.ConditionHolding] = ("Hedefte tutuyor", "Holding at the target"),
                [UiText.ConditionOverloaded] = ("Motor bu yükü taşıyamıyor", "The motor cannot carry this load"),
                [UiText.ConditionFault] = ("Arıza, motor kapatıldı", "Fault, motor switched off"),

                [UiText.Play] = ("Oynat", "Play"),
                [UiText.Pause] = ("Duraklat", "Pause"),
                [UiText.Step] = ("Adım", "Step"),
                [UiText.Reset] = ("Başa dön", "Reset"),
                [UiText.Speed] = ("Hız", "Speed"),
                [UiText.SaveCsv] = ("CSV kaydet", "Save CSV"),
                [UiText.FallingBehind] = (
                    "Cihaz yetişemiyor, simülasyon gerçek zamandan yavaş",
                    "The device cannot keep up, the simulation runs slower than real time"),
                [UiText.Target] = ("Hedef", "Target"),

                [UiText.ViewHome] = ("Genel", "Overview"),
                [UiText.ViewFront] = ("Ön", "Front"),
                [UiText.ViewSide] = ("Yan", "Side"),
                [UiText.ViewTop] = ("Üst", "Top"),
                [UiText.ViewFocus] = ("Kola odaklan", "Focus on arm"),
                [UiText.CentreOfMass] = ("Ağırlık merkezi", "Centre of mass"),

                [UiText.ControllerLocal] = ("Denetleyici: C# modeli", "Controller: C# model"),
                [UiText.ControllerStarting] = ("STM32F429ZI Renode içinde başlatılıyor…", "Starting the STM32F429ZI in Renode…"),
                [UiText.ControllerEmulated] = (
                    "Denetleyici: Renode içinde STM32F429ZI, firmware {0}",
                    "Controller: STM32F429ZI in Renode, firmware {0}"),
                [UiText.RenodeMissing] = (
                    "Renode bulunamadı. Kurulum için TITAN/README.md dosyasına bakın.",
                    "Renode was not found. See TITAN/README.md for the installation."),
                [UiText.EmulatorFailed] = (
                    "STM32F429ZI durdu, C# modeli devraldı. {0}",
                    "The STM32F429ZI stopped, the C# model took over. {0}"),
                [UiText.CsvSaved] = ("Kaydedildi: {0}", "Saved: {0}"),
                [UiText.CsvFailed] = ("Kaydedilemedi: {0}", "Could not save: {0}"),

                [UiText.PhoneExperiments] = ("Deneyler", "Experiments"),
                [UiText.PhoneSettings] = ("Ayarlar", "Settings"),
                [UiText.PhoneCharts] = ("Grafikler", "Charts"),
                [UiText.PhoneReadings] = ("Ölçümler", "Readings"),
                [UiText.PhoneView] = ("Görünüm", "View"),
                [UiText.PhonePanel] = ("Paneli aç veya kapat", "Open or close the panel"),
                [UiText.PhoneGestures] = ("1 parmak: döndür · 2 parmak: yakınlaş, kaydır", "1 finger: turn · 2 fingers: zoom, move"),
                [UiText.PhoneTorques] = ("Yatayda gereken {0}, eldeki {1} N·m", "Needs {0} when level, has {1} N·m"),
                [UiText.PhoneNeeded] = ("Gereken", "Needed"),
                [UiText.PhoneSimulatedNote] = (
                    "Hareket denkleminin ve motor modelinin 1 ms adımlı çözümü",
                    "Equation of motion and motor model, solved in steps of 1 ms"),
                [UiText.PhoneCalculatedNote] = ("Doğrudan formülden", "Straight from the formulas"),
                [UiText.PhoneControllerNote] = (
                    "Motoru STM32F429ZI yazılımının C# hâli yönetir. İşlemcinin emülasyonu yalnızca masaüstünde çalışır.",
                    "The C# version of the STM32F429ZI firmware drives the motor. The processor itself is only emulated on a computer."),
                [UiText.PhoneDecrease] = ("{0}: azalt", "{0}: decrease"),
                [UiText.PhoneIncrease] = ("{0}: artır", "{0}: increase"),
            };

        public static string Of(UiText text, Language language)
        {
            (string turkish, string english) = Texts[text];
            return language == Language.Turkish ? turkish : english;
        }
    }
}
