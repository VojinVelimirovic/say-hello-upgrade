function Page({children}) {
  return (
    <div className={StyledContainer}style={{ backgroundImage: "url('./bg.jpg')" }}>
    <div className="absolute inset-0 bg-gradient-bg opacity-80 "></div> 
    <div className="relative z-10 grid px-10 md:grid-cols-2 gap-4 md:gap-10 items-center">
      {children}
    </div>
    </div>
  )
}
const StyledContainer = "relative m-0 bg-cover bg-no-repeat bg-center min-h-screen overflow-y-auto";
export default Page