11.8

Furina：初始化![alt text](MarkdownPicture/image-38.png)

11.10

Furina：跑通了ramp阴影。存在一些问题

11.11

Furina：修复些许问题，优化了效果![alt text](MarkdownPicture/image-39.png)

![alt text](MarkdownPicture/image-40.png)

11.13

基于渲染方程修改了着色流程  
	diffuse和specular分别计算  
	采样ramp中根据lightmap.b的高光度在diffuse和spec之间线性插值  
    AO应用于diffuse  

修改了高光逻辑  
NdotV根据lightmap.b添加0.1正偏移，用于pow之后的高光亮度溢出  
添加了bloom和自发光    
![alt text](MarkdownPicture/image.png)  
![alt text](MarkdownPicture/image-1.png)  
![alt text](MarkdownPicture/image-2.png)    
![alt text](MarkdownPicture/image-3.png)  

11.18

Furina：测试描边，调整效果

11.20

Furina：排查问题，多pass能正常运行。添加描边

11.21

Furina：添加光源颜色（主光 + 环境光）
![alt text](MarkdownPicture/image-4.png)



12.11

添加了MetalMap，修改了渲染流程。  
![alt text](MarkdownPicture/image-5.png)  
![alt text](MarkdownPicture/image-6.png)

添加了迎光面菲涅尔  
![alt text](MarkdownPicture/image-7.png)

12.14  

修复：ambient 乘 brdf，颜色修正  
![alt text](MarkdownPicture/image-8.png)  
![alt text](MarkdownPicture/image-9.png)

12.16

手调描边颜色，  
修复：face不用分lightmap.a分描边材质  
![alt text](MarkdownPicture/image-10.png)  
![alt text](MarkdownPicture/image-11.png)