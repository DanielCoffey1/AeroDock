using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class AeroDock {
    static void Glow(DrawingContext c,Point p,double x,double y,string tint){
        var g=new RadialGradientBrush(Hue(tint),Hue("#00"+tint.Substring(3)));
        c.DrawEllipse(g,null,p,x,y);
    }
    static void LakeLight(DrawingContext c,double xCenter,double horizon,double scale){
        c.PushTransform(new TranslateTransform(xCenter,horizon));
        c.PushTransform(new ScaleTransform(scale,scale));
        c.PushClip(new RectangleGeometry(new Rect(-310,0,620,360)));
        // A diffuse shaft of light narrows toward the far shore. Each ripple
        // tapers at both ends and borrows its color from the sky or the lake.
        Glow(c,new Point(0,-9),286,219,"#8BFFBB93");
        Glow(c,new Point(0,-3),115,157,"#AAFFE7B4");
        Glow(c,new Point(0,88),184,162,"#41FFB3B0");
        var ripple=new Random(1148);
        for(int i=0;i<74;i++){
            double t=(i+ripple.NextDouble())/74;
            double y=2+222*t;
            double x=Math.Sin(27*t)*9+(ripple.NextDouble()-.5)*(93+144*t);
            double w=(6+ripple.NextDouble()*26)*(1+.6*t);
            double thick=.38+ripple.NextDouble()*.94;
            bool light=i%4!=0;
            Color tint=Hue(light?"#FFE4B7":"#895899");
            tint.A=(byte)((light?38+64*ripple.NextDouble():22+18*ripple.NextDouble())*(1-.78*t));
            var faint=tint;faint.A=0;
            var wash=new LinearGradientBrush(faint,faint,0);
            wash.GradientStops.Add(new GradientStop(tint,.43));
            var wave=new StreamGeometry();
            using(var g=wave.Open()){
                g.BeginFigure(new Point(x-w,y),true,true);
                g.QuadraticBezierTo(new Point(x-w*.17,y-thick*1.5),new Point(x+w,y+.18),true,false);
                g.QuadraticBezierTo(new Point(x+w*.12,y+thick),new Point(x-w,y),true,false);
            }
            c.DrawGeometry(wash,null,wave);
        }
        c.Pop();c.Pop();c.Pop();
    }
    // A widescreen companion to the Alpine sidebar. Work in a 1920 x 1080
    // coordinate space, then rasterize the geometry at native 4K.
    static void RenderTwilight(string path){
        var visual=new DrawingVisual();
        using(var c=visual.RenderOpen()){
            c.PushTransform(new ScaleTransform(2,2));
            var rand=new Random(338);
            var sky=Fade("#10122B","#FCA69C");
            sky.GradientStops.Add(new GradientStop(Hue("#272451"),.27));
            sky.GradientStops.Add(new GradientStop(Hue("#574994"),.52));
            sky.GradientStops.Add(new GradientStop(Hue("#AC77C7"),.71));
            sky.GradientStops.Add(new GradientStop(Hue("#F8A7B4"),.89));
            c.DrawRectangle(sky,null,new Rect(0,0,1920,754));
            var sun=new Point(1184,527);
            Glow(c,sun,840,538,"#82F185AD");
            Glow(c,sun,400,364,"#E6FFBC8D");
            Glow(c,sun,170,166,"#99FFDF92");
            for(int i=0;i<955;i++){
                var pt=new Point(rand.Next(1920),rand.Next(628));
                double s=rand.NextDouble(),r=.36+.99*s*s;
                var opacity=(byte)(rand.Next(85,225)*Math.Min(1,(628-pt.Y)/290));
                if(i%55==0){
                    Glow(c,pt,10,10,"#2AC9ADFF");
                    c.PushTransform(new TranslateTransform(pt.X,pt.Y));
                    Shape(c,Shade(opacity),"M0 -6L.95 -1 5 0 1 1 0 6 -1 1 -5 0 -1 -1Z");
                    c.Pop();
                }else c.DrawEllipse(Shade(opacity),null,pt,r,r);
            }
            Shape(c,Fade("#D1FFFAFE","#00FFFAFE",336),"M568 281L783 193 571 282Z");
            Shape(c,Fade("#B7FFFCF8","#00FFFCF8",336),"M1448 189L1558 145 1450 190Z");
            Glow(c,new Point(570,281),9,9,"#AAF7CBFF");
            c.DrawEllipse(Fade("#FFF8D9","#FFC69E"),null,sun,76,76);

            // Distant crags and the last sunlit faces along the mountain passes.
            Shape(c,Fade("#A977BE","#FFB1AC"),"M0 528L144 470 234 551 284 514 380 590 489 533 546 556 635 477 674 514 700 505 842 625 933 537 961 556 1002 530 1103 613 1151 585 1172 594 1258 564 1287 580 1387 497 1421 515 1483 446 1516 473 1537 466 1700 596 1756 541 1822 589 1920 476V762H0Z");
            Shape(c,Fade("#FFCAAF","#05FFC9B9"),"M474 543L489 533 546 556 635 477 611 514 593 517 555 585Z M917 553L933 537 961 556 1002 530 985 557 969 566 954 598Z M1287 580L1387 497 1368 531 1336 547 1312 586Z M1412 525L1483 446 1449 510 1431 513 1395 550Z");
            Shape(c,Fade("#7256A8","#D48BC4"),"M0 384L141 475 185 449 289 537 313 518 460 620 502 588 527 595 631 554 679 582 704 564 787 619 841 596 897 641 955 610 995 629 1032 611 1183 676 1289 607 1327 619 1424 559 1477 587 1542 541 1671 494 1718 529 1846 439 1920 479V762H0Z");
            Shape(c,Fade("#DC8CC9","#02FCC9D7"),"M631 554L679 582 704 564 787 619 841 596 897 641 848 619 818 634 778 645 699 582 687 603Z M1424 559L1367 614 1342 614 1291 657 1327 619Z");
            Shape(c,Fade("#514086","#AC75C1"),"M0 498L136 556 261 534 328 591 389 575 425 591 454 573 533 616 579 612 666 658 750 623 790 642 817 635 876 676 923 668 960 680 1013 671 1116 704 1243 663 1275 670 1323 642 1389 632 1444 609 1497 617 1584 564 1618 562 1730 446 1766 462 1818 405 1920 344V764H0Z");
            Shape(c,Fade("#423A80","#8664AE"),"M0 476L87 497 191 460 329 562 394 544 531 651 622 684 693 676 792 711 893 702 956 716 1044 728 1209 720 1333 687 1398 685 1481 650 1543 657 1619 617 1689 627 1815 508 1860 519 1920 494V764H0Z");

            var lake=Fade("#FCB09E","#3F397F");
            lake.GradientStops.Add(new GradientStop(Hue("#BE83BB"),.28));
            lake.GradientStops.Add(new GradientStop(Hue("#7164B2"),.61));
            c.DrawRectangle(lake,null,new Rect(0,748,1920,332));
            LakeLight(c,sun.X,748,1);
            rand=new Random(550);
            var tree=Geometry.Parse("M0 -100L-6 -79 -3 -80 -12 -63 -7 -65 -17 -46 -10 -49 -22 -25 -15 -28 -27 -7 -3 -12 -3 0 3 0 3 -12 27 -7 15 -28 22 -25 10 -49 17 -46 7 -65 12 -63 3 -80 6 -79Z");
            Action<double,double,double,Brush> pine=(x,y,h,fill)=>{
                c.PushTransform(new TranslateTransform(x,y));
                c.PushTransform(new ScaleTransform(h/116,h/100));c.DrawGeometry(fill,null,tree);
                c.Pop();c.Pop();
            };
            // For the narrow islands, build the tree line directly on the upper
            // ridge and clip the entire stand to the lower, water-facing edge.
            Action<string,double[],string,double,int,double> island=(color,ridge,bank,end,count,height)=>{
                var fill=Ink(color);
                double start=ridge[0],sign=end>start?1:-1;
                var edge=new StreamGeometry();
                using(var g=edge.Open()){
                    g.BeginFigure(new Point(start,ridge[1]),true,false);
                    for(int k=2;k<ridge.Length;k+=2)g.LineTo(new Point(ridge[k],ridge[k+1]),true,false);
                    g.LineTo(new Point(ridge[ridge.Length-2],1080),true,false);
                    g.LineTo(new Point(start,1080),true,false);
                }
                c.PushClip(Geometry.Parse(bank));
                c.DrawGeometry(fill,null,edge);
                for(int i=0;i<count;i++){
                    double t=rand.NextDouble(),x=start+(end-start)*t;
                    double h=height*(.22+rand.NextDouble())*(1-t*.75);
                    if(t>.76)h*=1-.92*(t-.76)/.24;
                    int k=2;
                    while(k<ridge.Length-2 && sign*(x-ridge[k])>0)k+=2;
                    double u=(x-ridge[k-2])/(ridge[k]-ridge[k-2]);
                    double ground=ridge[k-1]+u*(ridge[k+1]-ridge[k-1]);
                    pine(x,ground+h*(.10+.39*rand.NextDouble()),h,fill);
                }
                c.Pop();
            };
            island("#393573",new double[]{0,553,174,574,331,601,472,635,599,674,851,751,1027,776},
                "M0 0H1027V776L812 789 0 849Z",842,550,76);
            island("#393573",new double[]{1920,525,1718,615,1532,662,1424,724,1254,764},
                "M1920 0H1254V764L1671 768 1920 738Z",1378,430,76);
            island("#29275C",new double[]{0,545,196,627,427,689,654,771,862,817},
                "M0 0H862V817L532 849 0 897Z",692,383,101);
            island("#29275C",new double[]{1920,577,1740,618,1538,751,1431,782,1309,803},
                "M1920 0H1309V803L1920 819Z",1433,314,108);
            island("#1E1C46",new double[]{0,691,341,766,578,824,772,835,981,869,1212,888},
                "M0 0H1212V888L763 909 0 976Z",740,320,134);
            island("#1E1C46",new double[]{1920,683,1682,790,1589,792,1434,835,1362,841},
                "M1920 0H1362V841L1658 873 1920 864Z",1459,212,126);
            Action<string,string,double,double,double,double,int,double> shore=(color,outline,x0,x1,y0,y1,count,height)=>{
                var fill=Ink(color);Shape(c,fill,outline);
                for(int i=0;i<count;i++){
                    double t=rand.NextDouble();
                    double h=height*(.22+rand.NextDouble())*(1-t*.75);
                    // Taper the foreground stands so the tips are separated from the far bank.
                    if(t>.34)h*=1-.80*(t-.34)/.66;
                    pine(x0+(x1-x0)*t,y0+(y1-y0)*t+rand.NextDouble()*9,h,fill);
                }
            };
            shore("#141630","M0 697L347 807 594 874 787 937 1003 976 1350 925 1594 867 1920 813V1080H0Z",0,936,769,1001,425,221);
            shore("#141630","M1920 761L1505 894 1211 955 1021 997 1920 1080Z",1920,1220,846,992,259,200);
            shore("#0E1028","M0 732L188 824 460 926 722 984 1095 1029 1436 981 1746 859 1920 800V1080H0Z",0,638,803,990,130,231);
            shore("#0E1028","M1920 811L1482 978 1189 1022 1920 1080Z",1920,1420,849,1030,140,254);
            var near=Ink("#0E1028");
            pine(53,863,487,near);pine(163,871,325,near);pine(297,956,257,near);
            pine(1851,866,418,near);pine(1735,929,309,near);pine(1574,1008,204,near);
            c.Pop();
        }
        var bmp=new RenderTargetBitmap(3840,2160,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(path))encoder.Save(stream);
    }
}
